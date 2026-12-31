// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.Text.Json;
using Cratis.Chronicle.Auditing;
using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.Commands;
using Cratis.Chronicle.Contracts.Queries;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Diagnostics.OpenTelemetry.Tracing;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Events.Constraints;
using Cratis.Chronicle.EventSequences.Concurrency;
using Cratis.Chronicle.EventSources;
using Cratis.Chronicle.Identities;
using Cratis.Chronicle.Occurrences;
using Cratis.Chronicle.Reactors;
using Cratis.Chronicle.Reactors.SideEffects;
using Cratis.Chronicle.Transactions;
using Cratis.Monads;
using Cratis.Traces;
using Grpc.Core;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using ProtoBuf.Grpc;
using ContractCompleteStreamError = Cratis.Chronicle.Contracts.Sequences.CompleteStreamError;

namespace Cratis.Chronicle.EventSequences;

/// <summary>
/// Represents an implementation of <see cref="IEventSequence"/> for gRPC.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="EventSequence"/> class.
/// </remarks>
/// <param name="eventStoreName">Name of the event store.</param>
/// <param name="namespace">Namespace for the event store.</param>
/// <param name="eventSequenceId">The identifier of the event sequence.</param>
/// <param name="connection"><see cref="IChronicleConnection"/> for working with the connection to Chronicle.</param>
/// <param name="eventTypes">Known <see cref="IEventTypes"/>.</param>
/// <param name="constraints">Known <see cref="IConstraints"/>.</param>
/// <param name="eventSerializer">The <see cref="IEventSerializer"/> for serializing events.</param>
/// <param name="correlationIdAccessor"><see cref="ICorrelationIdAccessor"/> for getting correlation.</param>
/// <param name="concurrencyScopeStrategies"><see cref="IConcurrencyScopeStrategies"/> for managing concurrency scopes.</param>
/// <param name="causationManager"><see cref="ICausationManager"/> for getting causation.</param>
/// <param name="unitOfWorkManager"><see cref="IUnitOfWorkManager"/> for working with the unit of work.</param>
/// <param name="identityProvider"><see cref="IIdentityProvider"/> for resolving identity for operations.</param>
/// <param name="jsonSerializerOptions">JSON serializer options to use.</param>
/// <param name="activitySource">Optional <see cref="IActivitySource{T}"/> for tracing. Defaults to a source named <see cref="ClientActivity.SourceName"/> when not provided.</param>
/// <param name="sideEffectHandlers">Optional handlers used to recognize synchronous reactor return types.</param>
/// <param name="eventSources">Optional <see cref="IEventSources"/> for appending through event source definitions.</param>
/// <param name="telemetry">Optional event source id tracing configuration.</param>
/// <param name="tagResolver">Optional <see cref="EventTagResolver"/> resolving the named tags of every appended event. Defaults to the built-in enrichers only.</param>
public partial class EventSequence(
    EventStoreName eventStoreName,
    EventStoreNamespaceName @namespace,
    EventSequenceId eventSequenceId,
    IChronicleConnection connection,
    IEventTypes eventTypes,
    IConstraints constraints,
    IEventSerializer eventSerializer,
    ICorrelationIdAccessor correlationIdAccessor,
    IConcurrencyScopeStrategies concurrencyScopeStrategies,
    ICausationManager causationManager,
    IUnitOfWorkManager unitOfWorkManager,
    IIdentityProvider identityProvider,
    JsonSerializerOptions jsonSerializerOptions,
    IActivitySource<EventSequence>? activitySource = null,
    IReactorSideEffectHandlers? sideEffectHandlers = null,
    IEventSources? eventSources = null,
    ChronicleTelemetryOptions? telemetry = null,
    EventTagResolver? tagResolver = null) : IEventSequence, IEventSequenceWithReadProtection, IEventSequenceWithEffectReceipts
{
    /// <summary>
    /// Gets the default <see cref="IActivitySource{T}"/> for Chronicle client event sequence traces.
    /// </summary>
    internal static readonly IActivitySource<EventSequence> DefaultActivitySource =
        new ActivitySource<EventSequence>(new System.Diagnostics.ActivitySource(ClientActivity.SourceName));

    readonly EventSourceIdTagging _eventSourceIdTagging = new(telemetry ?? new());
    readonly ClientSpanNames _spanNames = telemetry?.SpanNames ?? ClientSpanNames.Legacy;
    readonly IChronicleServicesAccessor _servicesAccessor = (connection as IChronicleServicesAccessor)!;
    readonly IActivitySource<EventSequence> _activitySource = activitySource ?? DefaultActivitySource;
    readonly ILogger<EventSequence> _logger = (concurrencyScopeStrategies as ConcurrencyScopeStrategies)?.Logger ?? NullLogger<EventSequence>.Instance;

    EventSequenceAppendNotifications _appendNotifications = new();

    /// <inheritdoc/>
    public EventSequenceId Id => eventSequenceId;

    /// <inheritdoc/>
    public IObservable<IEnumerable<AppendedEventWithResult>> AppendOperations => _appendNotifications.Operations;

    /// <inheritdoc/>
    public ITransactionalEventSequence Transactional => new TransactionalEventSequence(this, unitOfWorkManager);

    /// <inheritdoc/>
    public bool SupportsIdempotentAppends => IdempotentAppendSupport.IsSupported(connection);

    /// <inheritdoc/>
    public bool SupportsScheduledAppends => ScheduledAppendSupport.IsSupported(connection);

    ConcurrencyOptions ConcurrencyOptions => concurrencyScopeStrategies.Options ?? new();

    /// <inheritdoc/>
    public async Task<PreparedEvent> Prepare(object @event)
    {
        var type = @event.GetType();
        ThrowIfUnknownEventType(eventTypes, type);
        return new(this, @event, eventTypes.GetEventTypeFor(type), (await eventSerializer.Serialize(@event)).ToJsonString(), SubjectResolver.ResolveFrom(@event), type.GetTags().ToImmutableList());
    }

    /// <inheritdoc/>
    public Task<AppendResult> AppendPrepared(
        EventSourceId eventSourceId,
        PreparedEvent preparedEvent,
        EventStreamType? eventStreamType = default,
        EventStreamId? eventStreamId = default,
        EventSourceType? eventSourceType = default,
        CorrelationId? correlationId = default,
        IEnumerable<string>? tags = default,
        ConcurrencyScope? concurrencyScope = default,
        DateTimeOffset? occurred = default,
        Subject? subject = default)
    {
        RequireAppendAllowed(nameof(AppendPrepared));
        ThrowIfNotOwner(preparedEvent);
        return AppendCore(eventSourceId, preparedEvent.Event, [], eventStreamType, eventStreamId, eventSourceType, correlationId, tags, concurrencyScope, occurred, subject, preparedEvent: preparedEvent);
    }

    /// <inheritdoc/>
    public Task<AppendResult> AppendPreparedThroughEventSource(
        Type eventSource,
        EventSourceId eventSourceId,
        PreparedEvent preparedEvent,
        string? eventStream = default,
        EventStreamId? eventStreamId = default,
        CorrelationId? correlationId = default,
        IEnumerable<string>? tags = default,
        ConcurrencyScope? concurrencyScope = default,
        DateTimeOffset? occurred = default,
        Subject? subject = default)
    {
        RequireAppendAllowed(nameof(AppendPreparedThroughEventSource));
        ThrowIfNotOwner(preparedEvent);
        var routing = ResolvedEventRouting.Resolve(eventSources, eventSource, eventStream, null, null);
        return AppendCore(
            eventSourceId,
            preparedEvent.Event,
            [],
            routing.StreamType,
            eventStreamId,
            routing.SourceType,
            correlationId,
            tags,
            concurrencyScope,
            occurred,
            subject,
            routing,
            preparedEvent);
    }

    /// <inheritdoc/>
    public async Task<ContentVerificationResult> VerifyContent(EventSequenceNumber sequenceNumber, PreparedEvent preparedEvent, EventSourceId? eventSourceId = default)
    {
        ReadProtectionGuard.Read(nameof(VerifyContent));
        ThrowIfNotOwner(preparedEvent);
        var result = await _servicesAccessor.Services.Sequences.VerifyContent(new()
        {
            EventStore = eventStoreName,
            Namespace = @namespace,
            EventSequenceId = eventSequenceId,
            SequenceNumber = sequenceNumber,
            EventType = preparedEvent.EventType.ToSequencesContract(),
            Content = preparedEvent.Content,
            EventSourceId = eventSourceId?.Value
        }).EnsureSuccess();

        return result.Result switch
        {
            Contracts.Sequences.ContentVerificationResult.Equal => ContentVerificationResult.Equal,
            Contracts.Sequences.ContentVerificationResult.Different => ContentVerificationResult.Different,
            _ => ContentVerificationResult.Unavailable
        };
    }

    /// <inheritdoc/>
    public Task<AppendResult> Append(
        EventSourceId eventSourceId,
        object @event,
        EventStreamType? eventStreamType = default,
        EventStreamId? eventStreamId = default,
        EventSourceType? eventSourceType = default,
        CorrelationId? correlationId = default,
        IEnumerable<string>? tags = default,
        ConcurrencyScope? concurrencyScope = default,
        DateTimeOffset? occurred = default,
        Subject? subject = default) =>
        AppendAdmitted(eventSourceId, @event, [], eventStreamType, eventStreamId, eventSourceType, correlationId, tags, concurrencyScope, occurred, subject);

    /// <inheritdoc/>
    public async Task<AppendResult> AppendThroughEventSource(
        Type eventSource,
        EventSourceId eventSourceId,
        object @event,
        string? eventStream = default,
        EventStreamId? eventStreamId = default,
        CorrelationId? correlationId = default,
        IEnumerable<string>? tags = default,
        ConcurrencyScope? concurrencyScope = default,
        DateTimeOffset? occurred = default,
        Subject? subject = default)
    {
        RequireAppendAllowed(nameof(AppendThroughEventSource));
        var routing = ResolvedEventRouting.Resolve(eventSources, eventSource, eventStream, null, null);
        return await AppendCore(
            eventSourceId,
            @event,
            [],
            routing.StreamType,
            eventStreamId,
            routing.SourceType,
            correlationId,
            tags,
            concurrencyScope,
            occurred,
            subject,
            routing);
    }

    /// <inheritdoc/>
    public async Task<AppendManyResult> AppendManyThroughEventSource(
        Type eventSource,
        EventSourceId eventSourceId,
        IEnumerable<object> events,
        string? eventStream = default,
        EventStreamId? eventStreamId = default,
        CorrelationId? correlationId = default,
        IEnumerable<string>? tags = default,
        ConcurrencyScope? concurrencyScope = default,
        DateTimeOffset? occurred = default,
        Subject? subject = default)
    {
        RequireAppendAllowed(nameof(AppendManyThroughEventSource));
        var routing = ResolvedEventRouting.Resolve(eventSources, eventSource, eventStream, null, null);
        return await AppendManyCore(
            eventSourceId,
            events,
            [],
            routing.StreamType,
            eventStreamId,
            routing.SourceType,
            correlationId,
            tags,
            concurrencyScope,
            occurred,
            subject,
            routing);
    }

    /// <inheritdoc/>
    public Task<AppendResult> AppendWithNamedTags(
        EventSourceId eventSourceId,
        object @event,
        IEnumerable<NamedTag> namedTags,
        EventStreamType? eventStreamType = default,
        EventStreamId? eventStreamId = default,
        EventSourceType? eventSourceType = default,
        CorrelationId? correlationId = default,
        IEnumerable<string>? tags = default,
        ConcurrencyScope? concurrencyScope = default,
        DateTimeOffset? occurred = default,
        Subject? subject = default) =>
        AppendAdmitted(eventSourceId, @event, namedTags, eventStreamType, eventStreamId, eventSourceType, correlationId, tags, concurrencyScope, occurred, subject, nameof(AppendWithNamedTags));

    /// <inheritdoc/>
    public Task<AppendResult> AppendOnce(
        EventSourceId eventSourceId,
        object @event,
        IdempotencyKey idempotencyKey,
        EventStreamType? eventStreamType = default,
        EventStreamId? eventStreamId = default,
        EventSourceType? eventSourceType = default,
        CorrelationId? correlationId = default,
        IEnumerable<string>? tags = default,
        ConcurrencyScope? concurrencyScope = default,
        DateTimeOffset? occurred = default,
        Subject? subject = default)
    {
        RequireAppendAllowed(nameof(AppendOnce));
        ArgumentNullException.ThrowIfNull(idempotencyKey);
        return AppendCore(eventSourceId, @event, [], eventStreamType, eventStreamId, eventSourceType, correlationId, tags, concurrencyScope, occurred, subject, idempotencyKey: idempotencyKey);
    }

    /// <inheritdoc/>
    public Task<AppendResult> AppendOnceWithNamedTags(
        EventSourceId eventSourceId,
        object @event,
        IdempotencyKey idempotencyKey,
        IEnumerable<NamedTag> namedTags,
        EventStreamType? eventStreamType = default,
        EventStreamId? eventStreamId = default,
        EventSourceType? eventSourceType = default,
        CorrelationId? correlationId = default,
        IEnumerable<string>? tags = default,
        ConcurrencyScope? concurrencyScope = default,
        DateTimeOffset? occurred = default,
        Subject? subject = default)
    {
        RequireAppendAllowed(nameof(AppendOnceWithNamedTags));
        ArgumentNullException.ThrowIfNull(idempotencyKey);
        return AppendCore(eventSourceId, @event, namedTags, eventStreamType, eventStreamId, eventSourceType, correlationId, tags, concurrencyScope, occurred, subject, idempotencyKey: idempotencyKey);
    }

    /// <inheritdoc/>
    public Task<AppendManyResult> AppendManyOnce(
        EventSourceId eventSourceId,
        IEnumerable<object> events,
        IdempotencyKey idempotencyKey,
        EventStreamType? eventStreamType = default,
        EventStreamId? eventStreamId = default,
        EventSourceType? eventSourceType = default,
        CorrelationId? correlationId = default,
        IEnumerable<string>? tags = default,
        ConcurrencyScope? concurrencyScope = default,
        DateTimeOffset? occurred = default,
        Subject? subject = default)
    {
        RequireAppendAllowed(nameof(AppendManyOnce));
        ArgumentNullException.ThrowIfNull(idempotencyKey);
        return AppendManyCore(eventSourceId, events, [], eventStreamType, eventStreamId, eventSourceType, correlationId, tags, concurrencyScope, occurred, subject, idempotencyKey: idempotencyKey);
    }

    /// <inheritdoc/>
    public Task<AppendManyResult> AppendManyOnceWithNamedTags(
        EventSourceId eventSourceId,
        IEnumerable<object> events,
        IdempotencyKey idempotencyKey,
        IEnumerable<NamedTag> namedTags,
        EventStreamType? eventStreamType = default,
        EventStreamId? eventStreamId = default,
        EventSourceType? eventSourceType = default,
        CorrelationId? correlationId = default,
        IEnumerable<string>? tags = default,
        ConcurrencyScope? concurrencyScope = default,
        DateTimeOffset? occurred = default,
        Subject? subject = default)
    {
        RequireAppendAllowed(nameof(AppendManyOnceWithNamedTags));
        ArgumentNullException.ThrowIfNull(idempotencyKey);
        return AppendManyCore(eventSourceId, events, namedTags, eventStreamType, eventStreamId, eventSourceType, correlationId, tags, concurrencyScope, occurred, subject, idempotencyKey: idempotencyKey);
    }

    /// <inheritdoc/>
    public Task<AppendManyResult> AppendMany(
        EventSourceId eventSourceId,
        IEnumerable<object> events,
        EventStreamType? eventStreamType = default,
        EventStreamId? eventStreamId = default,
        EventSourceType? eventSourceType = default,
        CorrelationId? correlationId = default,
        IEnumerable<string>? tags = default,
        ConcurrencyScope? concurrencyScope = default,
        DateTimeOffset? occurred = default,
        Subject? subject = default)
    {
        RequireAppendAllowed(nameof(AppendMany));
        return AppendManyCore(eventSourceId, events, [], eventStreamType, eventStreamId, eventSourceType, correlationId, tags, concurrencyScope, occurred, subject);
    }

    /// <inheritdoc/>
    public Task<AppendManyResult> AppendManyWithNamedTags(
        EventSourceId eventSourceId,
        IEnumerable<object> events,
        IEnumerable<NamedTag> namedTags,
        EventStreamType? eventStreamType = default,
        EventStreamId? eventStreamId = default,
        EventSourceType? eventSourceType = default,
        CorrelationId? correlationId = default,
        IEnumerable<string>? tags = default,
        ConcurrencyScope? concurrencyScope = default,
        DateTimeOffset? occurred = default,
        Subject? subject = default)
    {
        RequireAppendAllowed(nameof(AppendManyWithNamedTags));
        return AppendManyCore(eventSourceId, events, namedTags, eventStreamType, eventStreamId, eventSourceType, correlationId, tags, concurrencyScope, occurred, subject);
    }

    /// <inheritdoc/>
    public Task<AppendManyResult> AppendMany(
        IEnumerable<EventForEventSourceId> events,
        CorrelationId? correlationId = default,
        IEnumerable<string>? tags = default,
        IDictionary<EventSourceId, ConcurrencyScope>? concurrencyScopes = default)
    {
        RequireAppendAllowed(nameof(AppendMany));
        return AppendManyCore(events, [], correlationId, tags, concurrencyScopes);
    }

    /// <inheritdoc/>
    public Task<AppendManyResult> AppendManyWithNamedTags(
        IEnumerable<EventForEventSourceId> events,
        IEnumerable<NamedTag> namedTags,
        CorrelationId? correlationId = default,
        IEnumerable<string>? tags = default,
        IDictionary<EventSourceId, ConcurrencyScope>? concurrencyScopes = default)
    {
        RequireAppendAllowed(nameof(AppendManyWithNamedTags));
        return AppendManyCore(events, namedTags, correlationId, tags, concurrencyScopes);
    }

    /// <inheritdoc/>
    public Task<AppendManyResult> AppendMany(
        IEnumerable<EventForEventSourceId> events,
        CorrelationId? correlationId,
        IEnumerable<string>? tags,
        IEnumerable<KeyValuePair<EventSourceId, ConcurrencyScope>> concurrencyScopes)
    {
        RequireAppendAllowed(nameof(AppendMany));
        var batch = new EventsWithConcurrencyScopes(events, concurrencyScopes);
        return AppendManyCore(batch.Events, [], correlationId, tags, batch.Entries);
    }

    /// <inheritdoc/>
    public Task<AppendManyResult> AppendManyWithNamedTags(
        IEnumerable<EventForEventSourceId> events,
        IEnumerable<NamedTag> namedTags,
        CorrelationId? correlationId,
        IEnumerable<string>? tags,
        IEnumerable<KeyValuePair<EventSourceId, ConcurrencyScope>> concurrencyScopes)
    {
        RequireAppendAllowed(nameof(AppendManyWithNamedTags));
        var batch = new EventsWithConcurrencyScopes(events, concurrencyScopes);
        return AppendManyCore(batch.Events, namedTags, correlationId, tags, batch.Entries);
    }

    /// <inheritdoc/>
    public async Task<bool> HasEventsFor(EventSourceId eventSourceId)
    {
        ReadProtectionGuard.Read(nameof(HasEventsFor));
        return (await _servicesAccessor.Services.Sequences.HasEventsForEventSourceId(new()
        {
            EventStore = eventStoreName,
            Namespace = @namespace,
            EventSequenceId = eventSequenceId,
            EventSourceId = eventSourceId
        }).EnsureSuccess()).HasEvents;
    }

    /// <inheritdoc/>
    public async Task<EventMetadata?> GetMetadataAt(EventSequenceNumber sequenceNumber, CancellationToken cancellationToken = default)
    {
        ReadProtectionGuard.Read(nameof(GetMetadataAt));
        var metadata = await GetMetadataAt([sequenceNumber], cancellationToken);
        return metadata.GetValueOrDefault(sequenceNumber);
    }

    /// <inheritdoc/>
    public async Task<IImmutableDictionary<EventSequenceNumber, EventMetadata>> GetMetadataAt(IEnumerable<EventSequenceNumber> sequenceNumbers, CancellationToken cancellationToken = default)
    {
        ReadProtectionGuard.Read(nameof(GetMetadataAt));
        cancellationToken.ThrowIfCancellationRequested();
        var locators = sequenceNumbers.Take(EventMetadata.MaxLocators + 1).ToArray();
        if (locators.Length > EventMetadata.MaxLocators)
        {
            throw new TooManyEventLocators();
        }
        if (locators.Length == 0)
        {
            return ImmutableDictionary<EventSequenceNumber, EventMetadata>.Empty;
        }
        var request = new Contracts.Sequences.MetadataAtRequest
        {
            EventStore = eventStoreName,
            Namespace = @namespace,
            EventSequenceId = eventSequenceId,
            SequenceNumbers = locators.Select(_ => _.Value).Distinct().ToArray()
        };
        IEnumerable<Contracts.Sequences.EventMetadataResponse> result;
        try
        {
            result = await (await _servicesAccessor.GetServices(cancellationToken)).Sequences.MetadataAt(request, new CallContext(new CallOptions(cancellationToken: cancellationToken))).EnsureSuccess();
        }
        catch (RpcException exception) when (exception.StatusCode == StatusCode.Unimplemented)
        {
            throw new EventMetadataReadsNotSupported();
        }
        return result.Select(entry => new EventMetadata(
            entry.SequenceNumber,
            entry.EventTypeId,
            entry.EventSourceType,
            entry.EventSourceId,
            entry.EventStreamType,
            entry.EventStreamId,
            entry.Occurred,
            entry.CorrelationId,
            entry.Causation.Select(cause => new Causation(cause.Occurred, cause.Type, cause.Properties)).ToImmutableList(),
            ResolveMetadataIdentity(entry.CausedBy),
            (InitiatorType)entry.InitiatorType,
            entry.Tags.Select(tag => new Tag(tag)).ToImmutableList(),
            entry.Subject,
            entry.EventSourceName)).ToImmutableDictionary(_ => _.SequenceNumber);

        static ResolvedIdentity ResolveMetadataIdentity(Contracts.Sequences.ResolvedIdentity identity) => new(
            identity.Subject,
            identity.Name,
            identity.UserName,
            (IdentityResolution)identity.Resolution,
            identity.OnBehalfOf is null ? null : ResolveMetadataIdentity(identity.OnBehalfOf));
    }

    /// <inheritdoc/>
    public async Task<EventSequencePage> GetPage(EventSequencePageRequest request, CancellationToken cancellationToken = default)
    {
        ReadProtectionGuard.Read(nameof(GetPage));
        cancellationToken.ThrowIfCancellationRequested();
        if (request.Count is < 1 or > 1000)
        {
            throw new ArgumentOutOfRangeException(nameof(request), request.Count, "The page count must be between 1 and 1000.");
        }

        var filter = request.Filter;
        var pageRequest = new Contracts.Sequences.PageRequest
        {
            EventStore = eventStoreName,
            Namespace = @namespace,
            EventSequenceId = eventSequenceId,
            From = request.From?.Value,
            Count = request.Count,
            Backward = request.Direction == EventSequenceReadDirection.Backward,
            Until = request.Until?.Value,
            EventSourceId = filter?.EventSourceId?.Value,
            EventSourceType = filter?.EventSourceType?.Value,
            EventStreamType = filter?.EventStreamType?.Value,
            EventStreamId = filter?.EventStreamId?.Value,
            EventTypeIds = JoinEventTypeIds(filter?.EventTypes),
            Tags = filter?.Tags is null ? null : string.Join(',', filter.Tags.Select(tag => tag.Value))
        };
        var result = await (await _servicesAccessor.GetServices(cancellationToken)).Sequences.Page(pageRequest, new CallContext(new CallOptions(cancellationToken: cancellationToken))).EnsureSuccess();

        return new(
            result.Events.ToClient(eventStoreName, @namespace, eventTypes, jsonSerializerOptions),
            result.Next is { } next ? (EventSequenceNumber)next : null);
    }

    /// <inheritdoc/>
    public Task<EventSequencePage> GetLatest(int count, EventSequenceFilter? filter = default, CancellationToken cancellationToken = default) =>
        GetPage(EventSequencePageRequest.Backward(null, count, filter), cancellationToken);

    /// <inheritdoc/>
    public async Task<IImmutableList<AppendedEvent>> GetFromSequenceNumber(
        EventSequenceNumber sequenceNumber,
        EventSourceId? eventSourceId = default,
        IEnumerable<EventType>? filterEventTypes = default)
    {
        ReadProtectionGuard.Read(nameof(GetFromSequenceNumber));
        var result = await _servicesAccessor.Services.Sequences.FromSequenceNumber(new()
        {
            EventStore = eventStoreName,
            Namespace = @namespace,
            EventSequenceId = eventSequenceId,
            FromEventSequenceNumber = sequenceNumber,
            EventSourceId = eventSourceId?.Value,
            EventTypeIds = JoinEventTypeIds(filterEventTypes)
        }).EnsureSuccess();

        return result.ToClient(eventStoreName, @namespace, eventTypes, jsonSerializerOptions);
    }

    /// <inheritdoc/>
    public async Task<IImmutableList<AppendedEvent>> GetFromSequenceNumberWithErasedProperties(
        EventSequenceNumber sequenceNumber,
        EventSourceId? eventSourceId = default,
        IEnumerable<EventType>? filterEventTypes = default)
    {
        ReadProtectionGuard.Read(nameof(GetFromSequenceNumberWithErasedProperties));
        var result = await _servicesAccessor.Services.Sequences.FromSequenceNumberWithErasedProperties(new()
        {
            EventStore = eventStoreName,
            Namespace = @namespace,
            EventSequenceId = eventSequenceId,
            FromEventSequenceNumber = sequenceNumber,
            EventSourceId = eventSourceId?.Value,
            EventTypeIds = JoinEventTypeIds(filterEventTypes)
        }).EnsureSuccess();

        return result.ToClient(eventStoreName, @namespace, eventTypes, jsonSerializerOptions);
    }

    /// <inheritdoc/>
    public async Task<IImmutableList<AppendedEvent>> GetForEventSourceIdAndEventTypes(
        EventSourceId eventSourceId,
        IEnumerable<EventType> filterEventTypes,
        EventStreamType? eventStreamType = default,
        EventStreamId? eventStreamId = default,
        EventSourceType? eventSourceType = default)
    {
        ReadProtectionGuard.Read(nameof(GetForEventSourceIdAndEventTypes));
        var result = await _servicesAccessor.Services.Sequences.ForEventSourceIdAndEventTypes(new()
        {
            EventStore = eventStoreName,
            Namespace = @namespace,
            EventSequenceId = eventSequenceId,
            EventSourceId = eventSourceId,
            EventTypeIds = JoinEventTypeIds(filterEventTypes),
            EventStreamType = eventStreamType?.Value,
            EventStreamId = eventStreamId?.Value,
            EventSourceType = eventSourceType?.Value
        }).EnsureSuccess();

        return result.ToClient(eventStoreName, @namespace, eventTypes, jsonSerializerOptions);
    }

    /// <inheritdoc/>
    public async Task<EventSequenceNumber> GetNextSequenceNumber()
    {
        ReadProtectionGuard.Read(nameof(GetNextSequenceNumber));
        var tail = await GetTailSequenceNumber();
        return tail.IsUnavailable ? EventSequenceNumber.First : tail.Value + 1;
    }

    /// <inheritdoc/>
    public async Task<EventSequenceNumber> GetTailSequenceNumber(
        EventSourceId? eventSourceId = default,
        EventSourceType? eventSourceType = default,
        EventStreamType? eventStreamType = default,
        EventStreamId? eventStreamId = default,
        IEnumerable<EventType>? filterEventTypes = default)
    {
        ReadProtectionGuard.Read(nameof(GetTailSequenceNumber));
        return (await _servicesAccessor.Services.Sequences.TailSequenceNumber(new()
        {
            EventStore = eventStoreName,
            Namespace = @namespace,
            EventSequenceId = eventSequenceId,
            EventSourceId = eventSourceId?.Value,
            EventSourceType = eventSourceType?.Value,
            EventStreamType = eventStreamType?.Value,
            EventStreamId = eventStreamId?.Value,
            EventTypeIds = JoinEventTypeIds(filterEventTypes)
        }).EnsureSuccess()).SequenceNumber;
    }

    /// <inheritdoc/>
    public async Task<EventSequenceNumber> GetTailSequenceNumberWithCancellation(
        CancellationToken cancellationToken,
        EventSourceId? eventSourceId = default,
        EventSourceType? eventSourceType = default,
        EventStreamType? eventStreamType = default,
        EventStreamId? eventStreamId = default,
        IEnumerable<EventType>? filterEventTypes = default)
    {
        ReadProtectionGuard.Read(nameof(GetTailSequenceNumberWithCancellation));
        cancellationToken.ThrowIfCancellationRequested();
        var request = new Contracts.Sequences.TailSequenceNumberRequest
        {
            EventStore = eventStoreName,
            Namespace = @namespace,
            EventSequenceId = eventSequenceId,
            EventSourceId = eventSourceId?.Value,
            EventSourceType = eventSourceType?.Value,
            EventStreamType = eventStreamType?.Value,
            EventStreamId = eventStreamId?.Value,
            EventTypeIds = JoinEventTypeIds(filterEventTypes)
        };
        var services = await _servicesAccessor.GetServices(cancellationToken);
        return (await services.Sequences.TailSequenceNumber(request, new CallContext(new CallOptions(cancellationToken: cancellationToken))).EnsureSuccess()).SequenceNumber;
    }

    /// <inheritdoc/>
    public async Task<EventSequenceNumber> GetTailSequenceNumberForObserver(Type type)
    {
        ReadProtectionGuard.Read(nameof(GetTailSequenceNumberForObserver));
        var observerEventTypes = ReactorInvoker.GetEventTypesFor(eventTypes, type, sideEffectHandlers);
        return await GetTailSequenceNumber(filterEventTypes: observerEventTypes);
    }

    /// <inheritdoc/>
    public async Task Revise(EventSequenceNumber sequenceNumber, object @event)
    {
        ReadProtectionGuard.Append(nameof(Revise), "event revision");
        var eventClrType = @event.GetType();
        ThrowIfUnknownEventType(eventTypes, eventClrType);

        var eventType = eventTypes.GetEventTypeFor(eventClrType);
        var content = (await eventSerializer.Serialize(@event)).ToJsonString();
        var causation = causationManager.GetCurrentChain();
        var identity = identityProvider.GetCurrent();

        await _servicesAccessor.Services.Sequences.Revise(new()
        {
            EventStore = eventStoreName,
            Namespace = @namespace,
            EventSequenceId = eventSequenceId,
            SequenceNumber = sequenceNumber,
            EventType = eventType.ToSequencesContract(),
            Content = content,
            Causation = causation.ToSequencesContract(),
            CausedBy = identity.ToSequencesContract()
        }).EnsureSuccess();
    }

    /// <inheritdoc/>
    public async Task<AppendResult> Compensate(
        EventSequenceNumber compensationFor,
        object @event,
        CorrelationId? correlationId = default,
        IEnumerable<string>? tags = default,
        DateTimeOffset? occurred = default)
    {
        RequireAppendAllowed(nameof(Compensate));
        var preparedEvent = await Prepare(@event);
        correlationId ??= correlationIdAccessor.Current;
        var causation = causationManager.GetCurrentChain();
        var identity = identityProvider.GetCurrent();
        var allTags = preparedEvent.Tags.Concat(tags ?? []).Distinct().ToList();

        var response = await _servicesAccessor.Services.Sequences.Compensate(new()
        {
            EventStore = eventStoreName,
            Namespace = @namespace,
            EventSequenceId = eventSequenceId,
            CompensationFor = compensationFor,
            EventType = preparedEvent.EventType.ToSequencesContract(),
            Content = preparedEvent.Content,
            CorrelationId = correlationId,
            Tags = allTags,
            Occurred = ToWireOccurred(occurred),
            Causation = causation.ToSequencesContract(),
            CausedBy = identity.ToSequencesContract()
        }).EnsureSuccess();

        return ResolveViolationMessages(response.ToClient()) with
        {
            EventStore = eventStoreName,
            EventStoreNamespace = @namespace,
            EventSequenceId = eventSequenceId,
            EventTypes = [preparedEvent.EventType],
            Observers = GetObservers()
        };
    }

    /// <inheritdoc/>
    public async Task<ScheduleAppendResult> ScheduleAppend(
        string key,
        DateTimeOffset due,
        EventSourceId eventSourceId,
        object @event,
        EventStreamType? eventStreamType = default,
        EventStreamId? eventStreamId = default,
        EventSourceType? eventSourceType = default,
        CorrelationId? correlationId = default,
        IEnumerable<string>? tags = default,
        DateTimeOffset? occurred = default,
        Subject? subject = default)
    {
        RequireAppendAllowed(nameof(ScheduleAppend));
        ScheduledAppendSupport.Require(connection);
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        var preparedEvent = await Prepare(@event);
        var resolvedEventSourceType = ResolveEventSourceType(eventSourceType);
        var resolvedEventStreamType = ResolveEventStreamType(eventStreamType);
        var resolvedEventStreamId = ResolveEventStreamId(eventStreamId);
        correlationId ??= correlationIdAccessor.Current;
        subject ??= preparedEvent.Subject;
        var causation = causationManager.GetCurrentChain();
        var identity = identityProvider.GetCurrent();
        var allTags = preparedEvent.Tags.Concat(tags ?? []).Distinct().ToList();
        var namedTags = ResolveTags(eventSourceId, preparedEvent.EventType, @event, []);

        var response = await ScheduledAppendSupport.Wrap(async () => await _servicesAccessor.Services.Sequences.ScheduleAppend(new()
        {
            EventStore = eventStoreName,
            Namespace = @namespace,
            EventSequenceId = eventSequenceId,
            Key = key,
            Due = due,
            EventSourceType = resolvedEventSourceType,
            EventSourceId = eventSourceId,
            EventStreamType = resolvedEventStreamType,
            EventStreamId = resolvedEventStreamId,
            EventType = preparedEvent.EventType.ToSequencesContract(),
            Content = preparedEvent.Content,
            NamedTags = namedTags.Select(tag => tag.ToSequencesContract()).ToArray(),
            CorrelationId = correlationId,
            Tags = allTags,
            Occurred = ToWireOccurred(occurred),
            Subject = subject?.Value,
            Causation = causation.ToSequencesContract(),
            CausedBy = identity.ToSequencesContract()
        }).EnsureSuccess());

        return response.ToClient();
    }

    /// <inheritdoc/>
    public Task<AppendManyResult> AppendManyWithSchedules(
        IEnumerable<EventForEventSourceId> events,
        IEnumerable<ScheduledEvent> schedules,
        CorrelationId? correlationId = default,
        IEnumerable<string>? tags = default,
        IEnumerable<KeyValuePair<EventSourceId, ConcurrencyScope>>? concurrencyScopes = default)
    {
        RequireAppendAllowed(nameof(AppendManyWithSchedules));
        ScheduledAppendSupport.RequireWithAppend(connection);

        // A namespace binding commits its events under the namespace's fence, a different transaction from the schedules' storage.
        if (_namespaceBinding is not null) throw new ScheduledAppendsNotSupported(GetType());

        return AppendManyCore([.. events], [], correlationId, tags, concurrencyScopes, schedules: [.. schedules]);
    }

    /// <inheritdoc/>
    public async Task<CancelScheduledAppendResult> CancelScheduledAppend(string key)
    {
        RequireAppendAllowed(nameof(CancelScheduledAppend));
        ScheduledAppendSupport.Require(connection);
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        var response = await ScheduledAppendSupport.Wrap(async () => await _servicesAccessor.Services.Sequences.CancelScheduledAppend(new()
        {
            EventStore = eventStoreName,
            Namespace = @namespace,
            EventSequenceId = eventSequenceId,
            Key = key
        }).EnsureSuccess());

        return response.ToClient();
    }

    /// <inheritdoc/>
    public async Task<ScheduledAppend?> GetScheduledAppend(string key)
    {
        ReadProtectionGuard.Read(nameof(GetScheduledAppend));
        ScheduledAppendSupport.Require(connection);
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        var response = await ScheduledAppendSupport.Wrap(async () => await _servicesAccessor.Services.Sequences.GetScheduledAppend(new()
        {
            EventStore = eventStoreName,
            Namespace = @namespace,
            EventSequenceId = eventSequenceId,
            Key = key
        }).EnsureSuccess());

        return response?.ToClient();
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<ScheduledAppend>> GetScheduledAppends(
        EventSourceId? eventSourceId = default,
        ScheduledAppendState? state = default,
        int? limit = default)
    {
        ReadProtectionGuard.Read(nameof(GetScheduledAppends));
        ScheduledAppendSupport.Require(connection);
        var response = await ScheduledAppendSupport.Wrap(async () => await _servicesAccessor.Services.Sequences.GetScheduledAppends(new()
        {
            EventStore = eventStoreName,
            Namespace = @namespace,
            EventSequenceId = eventSequenceId,
            EventSourceId = eventSourceId?.Value,
            State = state is { } value ? (Contracts.ScheduledAppends.ScheduledAppendStateFilter)((int)value + 1) : Contracts.ScheduledAppends.ScheduledAppendStateFilter.Any,
            Limit = limit
        }).EnsureSuccess());

        return response.Select(_ => _.ToClient()).ToArray();
    }

    /// <inheritdoc/>
    public async Task Redact(EventSequenceNumber sequenceNumber, RedactionReason reason)
    {
        ReadProtectionGuard.Append(nameof(Redact), "event redaction");
        var causation = causationManager.GetCurrentChain();
        var identity = identityProvider.GetCurrent();
        await _servicesAccessor.Services.Sequences.Redact(new()
        {
            EventStore = eventStoreName,
            Namespace = @namespace,
            EventSequenceId = eventSequenceId,
            SequenceNumber = sequenceNumber,
            Reason = reason,
            Causation = causation.ToSequencesContract(),
            CausedBy = identity.ToSequencesContract()
        }).EnsureSuccess();
    }

    /// <inheritdoc/>
    public async Task Redact(EventSourceId eventSourceId, RedactionReason reason, params Type[] clrEventTypes)
    {
        ReadProtectionGuard.Append(nameof(Redact), "event redaction");
        var eventTypeIds = clrEventTypes.Select(t => eventTypes.GetEventTypeFor(t).Id.Value).ToList();
        var causation = causationManager.GetCurrentChain();
        var identity = identityProvider.GetCurrent();
        await _servicesAccessor.Services.Sequences.RedactForEventSource(new()
        {
            EventStore = eventStoreName,
            Namespace = @namespace,
            EventSequenceId = eventSequenceId,
            EventSourceId = eventSourceId,
            Reason = reason,
            EventTypes = eventTypeIds,
            Causation = causation.ToSequencesContract(),
            CausedBy = identity.ToSequencesContract()
        }).EnsureSuccess();
    }

    /// <inheritdoc/>
    public async Task<Guid> Copy(EventSourceId sourceId, EventSourceId targetId, params Type[] clrEventTypes)
    {
        ReadProtectionGuard.Append(nameof(Copy), "event copy");
        var eventTypeIds = clrEventTypes.Select(t => eventTypes.GetEventTypeFor(t).Id.Value).ToList();
        return await _servicesAccessor.Services.Sequences.CopyEventsForEventSource(new()
        {
            EventStore = eventStoreName,
            Namespace = @namespace,
            EventSequenceId = eventSequenceId,
            SourceId = sourceId,
            TargetId = targetId,
            EventTypes = eventTypeIds
        }).EnsureSuccess();
    }

    /// <inheritdoc/>
    public async Task<Result<EventSequenceNumber, CompleteStreamError>> CompleteStream(EventStreamType eventStreamType, EventStreamId eventStreamId)
    {
        ReadProtectionGuard.CompleteStream(new(eventStoreName, @namespace, eventSequenceId));
        var response = await _servicesAccessor.Services.Sequences.CompleteStream(new()
        {
            EventStore = eventStoreName,
            Namespace = @namespace,
            EventSequenceId = eventSequenceId,
            EventStreamType = eventStreamType,
            EventStreamId = eventStreamId
        }).EnsureSuccess();

        if (response.IsSuccess)
        {
            return (EventSequenceNumber)response.SequenceNumber;
        }

        return response.Error switch
        {
            ContractCompleteStreamError.DefaultStreamCannotBeCompleted => CompleteStreamError.DefaultStreamCannotBeCompleted,
            _ => CompleteStreamError.AlreadyCompleted
        };
    }

    /// <inheritdoc/>
    public async Task<Result<EventSequenceNumber, CompleteStreamError>> CompleteStream(ClosedStreamScope scope, EventSequenceNumber? expectedTailSequenceNumber = default)
    {
        ReadProtectionGuard.CompleteStream(new(eventStoreName, @namespace, eventSequenceId));
        var response = await WithClosedStreamScopeSupport(() => _servicesAccessor.Services.Sequences.CompleteStreamScope(new()
        {
            EventStore = eventStoreName,
            Namespace = @namespace,
            EventSequenceId = eventSequenceId,
            EventSourceId = scope.EventSourceId?.Value,
            EventSourceType = scope.EventSourceType?.Value,
            EventStreamType = scope.EventStreamType?.Value,
            EventStreamId = scope.EventStreamId?.Value,
            ExpectedTailSequenceNumber = expectedTailSequenceNumber?.Value
        }).EnsureSuccess());

        return response.IsSuccess
            ? (EventSequenceNumber)response.SequenceNumber
            : response.Error switch
            {
                ContractCompleteStreamError.DefaultStreamCannotBeCompleted => CompleteStreamError.DefaultStreamCannotBeCompleted,
                ContractCompleteStreamError.EmptyScope => CompleteStreamError.EmptyScope,
                ContractCompleteStreamError.ExpectedTailMismatch => CompleteStreamError.ExpectedTailMismatch,
                ContractCompleteStreamError.AlreadyCompleted => CompleteStreamError.AlreadyCompleted,
                _ => throw new UnknownCompleteStreamError((int)response.Error)
            };
    }

    /// <inheritdoc/>
    public async Task<bool> IsStreamCompleted(ClosedStreamScope scope)
    {
        ReadProtectionGuard.Read(nameof(IsStreamCompleted));
        var response = await WithClosedStreamScopeSupport(() => _servicesAccessor.Services.Sequences.IsStreamScopeCompleted(new()
        {
            EventStore = eventStoreName,
            Namespace = @namespace,
            EventSequenceId = eventSequenceId,
            EventSourceId = scope.EventSourceId?.Value,
            EventSourceType = scope.EventSourceType?.Value,
            EventStreamType = scope.EventStreamType?.Value,
            EventStreamId = scope.EventStreamId?.Value
        }).EnsureSuccess());

        return response.IsCompleted;
    }

    /// <inheritdoc/>
    public Task<bool> IsStreamCompleted(EventStreamType eventStreamType, EventStreamId eventStreamId)
    {
        ReadProtectionGuard.Read(nameof(IsStreamCompleted));
        return IsStreamCompleted(ClosedStreamScope.ForStream(
            eventStreamType.Value.Length == 0 ? EventStreamType.All : eventStreamType,
            eventStreamId.Value.Length == 0 ? EventStreamId.Default : eventStreamId));
    }

    /// <inheritdoc/>
    public async Task<IImmutableList<ClosedStream>> GetClosedStreams(ClosedStreamScope? within = default)
    {
        ReadProtectionGuard.Read(nameof(GetClosedStreams));
        var response = await WithClosedStreamScopeSupport(() => _servicesAccessor.Services.Sequences.ClosedStreams(new()
        {
            EventStore = eventStoreName,
            Namespace = @namespace,
            EventSequenceId = eventSequenceId,
            EventSourceId = within?.EventSourceId?.Value,
            EventSourceType = within?.EventSourceType?.Value,
            EventStreamType = within?.EventStreamType?.Value,
            EventStreamId = within?.EventStreamId?.Value
        }).EnsureSuccess());

        return response.Select(row => new ClosedStream(
            new(
                row.EventSourceId is null ? null : new EventSourceId(row.EventSourceId),
                row.EventSourceType is null ? null : new EventSourceType(row.EventSourceType),
                row.EventStreamType is null ? null : new EventStreamType(row.EventStreamType),
                row.EventStreamId is null ? null : new EventStreamId(row.EventStreamId)),
            row.Origin == Contracts.Sequences.ClosedStreamOrigin.CompleteStream ? ClosedStreamOrigin.CompleteStream : ClosedStreamOrigin.ClosingEvent,
            row.ClosedBy is null ? null : new ConstraintName(row.ClosedBy),
            row.SequenceNumber,
            row.ClosedAt)).ToImmutableList();
    }

    /// <inheritdoc/>
    Task<AppendManyResult> IEventSequenceWithReadProtection.AppendMany(
        IEnumerable<EventForEventSourceId> events,
        IEnumerable<NamedTag> namedTags,
        IEnumerable<KeyValuePair<EventSourceId, ConcurrencyScope>> scopes,
        ReadProtectionCommit commit)
    {
        if (commit.Target != new ReadProtectionTarget(eventStoreName, @namespace, eventSequenceId)) throw new ReadDependencyTargetMismatch("trusted commit");
        ReadProtectionMerge.ValidateTargetsAndLabels(commit.Target, commit.Contributions);
        foreach (var contribution in commit.Contributions.Where(_ => _.Scope.EventSourceId is not null && _.Scope.EventSourceId != _.Label))
        {
            throw new ConcurrencyScopeEventSourceIdDoesNotMatchLabel(contribution.Label, contribution.Scope.EventSourceId!);
        }
        return AppendManyCore(events, namedTags, concurrencyScopes: scopes, readProtectionCommit: commit);
    }

    /// <inheritdoc/>
    Task<AppendManyResult> IEventSequenceWithEffectReceipts.AppendManyWithEffectReceipt(
        IEnumerable<EventForEventSourceId> events,
        IEnumerable<KeyValuePair<EventSourceId, ConcurrencyScope>> scopes,
        Contracts.Occurrences.EffectReceipt receipt,
        ReadProtectionCommit? readProtectionCommit)
    {
        EffectReceiptSupport.Require(connection);
        if (readProtectionCommit is not null)
        {
            if (readProtectionCommit.Target != new ReadProtectionTarget(eventStoreName, @namespace, eventSequenceId)) throw new ReadDependencyTargetMismatch("trusted receipted commit");
            ReadProtectionMerge.ValidateTargetsAndLabels(readProtectionCommit.Target, readProtectionCommit.Contributions);
        }

        return AppendManyForEventSources(events, null, null, scopes, [], readProtectionCommit, receipt);
    }

    /// <summary>
    /// Commits the captured batch without reopening public append admission.
    /// </summary>
    /// <param name="events">The unit's captured events.</param>
    /// <param name="scopes">The unit's captured concurrency scopes.</param>
    /// <returns>The append result.</returns>
    internal Task<AppendManyResult> AppendManyForUnitOfWork(
        IEnumerable<EventForEventSourceId> events,
        IEnumerable<KeyValuePair<EventSourceId, ConcurrencyScope>> scopes) =>
        AppendManyCore(events, [], concurrencyScopes: scopes);

    /// <summary>Checks whether this is the event log for the exact decision-read target.</summary>
    /// <param name="store">The expected event store.</param>
    /// <param name="targetNamespace">The expected namespace.</param>
    /// <returns>Whether this sequence belongs to the target.</returns>
    internal bool MatchesTarget(EventStoreName store, EventStoreNamespaceName targetNamespace) =>
        eventStoreName == store && @namespace == targetNamespace && eventSequenceId == EventSequenceId.Log;

    /// <summary>
    /// Appends guarded reactor results, deriving keys only after the effective guards are known.
    /// </summary>
    /// <param name="reactorContext">The context of the delivery.</param>
    /// <param name="events">The events in their returned order.</param>
    /// <param name="concurrencyScopes">The concurrency scopes for the append.</param>
    /// <returns>The append outcome.</returns>
    internal Task<AppendManyResult> AppendManyReturnedEvents(
        ReactorContext reactorContext,
        IEnumerable<EventForEventSourceId> events,
        IEnumerable<KeyValuePair<EventSourceId, ConcurrencyScope>> concurrencyScopes)
    {
        RequireAppendAllowed(nameof(AppendMany));
        return AppendManyCore(events, [], concurrencyScopes: concurrencyScopes, returnedBy: reactorContext);
    }

    static void RequireAppendAllowed(string operation)
    {
        ImmediateAppendGuard.Append(operation);
        ReadProtectionGuard.Append(operation);
    }

    static async Task<TResult> WithClosedStreamScopeSupport<TResult>(Func<Task<TResult>> call)
    {
        try
        {
            return await call();
        }
        catch (RpcException exception) when (exception.StatusCode == StatusCode.Unimplemented)
        {
            throw new ClosedStreamScopesNotSupported();
        }
    }

    static EventSourceType ResolveEventSourceType(EventSourceType? value) =>
        string.IsNullOrEmpty(value?.Value) ? EventSourceType.Default : value;

    static EventStreamType ResolveEventStreamType(EventStreamType? value) =>
        string.IsNullOrEmpty(value?.Value) ? EventStreamType.All : value;

    static EventStreamId ResolveEventStreamId(EventStreamId? value) =>
        string.IsNullOrEmpty(value?.Value) ? (EventStreamId)EventStreamId.Default : value;

    static ReadOnlyCollection<string> CaptureSubmittedTags(IEnumerable<string> tags) => tags.ToList().AsReadOnly();

    static ImmutableList<Tag> ToContextTags(IEnumerable<string>? tags) => (tags ?? []).Distinct().Select(tag => new Tag(tag)).ToImmutableList();

    static void ThrowIfUnknownEventType(IEventTypes eventTypes, Type eventClrType)
    {
        if (!eventTypes.HasFor(eventClrType))
        {
            throw new UnknownEventType(eventClrType);
        }
    }

    static string? JoinEventTypeIds(IEnumerable<EventType>? filterEventTypes) =>
        filterEventTypes is null ? null : string.Join(',', filterEventTypes.Select(_ => _.Id.Value));

    /// <summary>
    /// Converts a nullable occurred time to its wire representation.
    /// </summary>
    /// <param name="occurred">The occurred time, or <see langword="null"/> when not specified.</param>
    /// <returns>The <see cref="Contracts.Primitives.SerializableDateTimeOffset"/> to send.</returns>
    /// <remarks>
    /// <see cref="Contracts.Primitives.SerializableDateTimeOffset"/>'s own nullable-accepting conversion produces a
    /// null reference for a null input, but the wire field is declared non-nullable - protobuf-net represents
    /// "absent" as a default-constructed instance (an empty <c language="csharp">Value</c> string), not a missing message. Coalescing
    /// to <see cref="DateTimeOffset.MinValue"/> before converting would pick the non-nullable operator, but that
    /// operator serializes the value as a real (wrong) timestamp rather than the empty string the server's own
    /// SerializableDateTimeOffset-to-DateTimeOffset? conversion recognizes as "not specified".
    /// </remarks>
    static Contracts.Primitives.SerializableDateTimeOffset ToWireOccurred(DateTimeOffset? occurred) =>
        (Contracts.Primitives.SerializableDateTimeOffset?)occurred ?? new Contracts.Primitives.SerializableDateTimeOffset();

    void ThrowIfNotOwner(PreparedEvent preparedEvent)
    {
        if (!ReferenceEquals(preparedEvent.Owner, this))
        {
            throw new PreparedEventBelongsToAnotherSequence();
        }
    }

    Task<AppendResult> AppendAdmitted(
        EventSourceId eventSourceId,
        object @event,
        IEnumerable<NamedTag> namedTags,
        EventStreamType? eventStreamType,
        EventStreamId? eventStreamId,
        EventSourceType? eventSourceType,
        CorrelationId? correlationId,
        IEnumerable<string>? tags,
        ConcurrencyScope? concurrencyScope,
        DateTimeOffset? occurred,
        Subject? subject,
        string operation = nameof(Append))
    {
        RequireAppendAllowed(operation);
        return AppendCore(eventSourceId, @event, namedTags, eventStreamType, eventStreamId, eventSourceType, correlationId, tags, concurrencyScope, occurred, subject);
    }

    IReadOnlyList<NamedTag> ResolveTags(EventSourceId eventSourceId, EventType eventType, object @event, IEnumerable<NamedTag> existing) =>
        (tagResolver ?? EventTagResolver.Default).ResolveTags(new EventTagContext(eventStoreName, eventSequenceId, eventSourceId, eventType, @event, NamedTagConverters.Merge([], existing)));

    async Task<AppendResult> AppendCore(
        EventSourceId eventSourceId,
        object @event,
        IEnumerable<NamedTag> namedTags,
        EventStreamType? eventStreamType = default,
        EventStreamId? eventStreamId = default,
        EventSourceType? eventSourceType = default,
        CorrelationId? correlationId = default,
        IEnumerable<string>? tags = default,
        ConcurrencyScope? concurrencyScope = default,
        DateTimeOffset? occurred = default,
        Subject? subject = default,
        ResolvedEventRouting? routing = default,
        PreparedEvent? preparedEvent = default,
        IdempotencyKey? idempotencyKey = default)
    {
        if (idempotencyKey is not null) IdempotentAppendSupport.Require(connection);
        ExplicitConcurrencyScope.ValidateRoute(concurrencyScope, routing, ConcurrencyOptions);
        var resolvedEventStreamType = ResolveEventStreamType(eventStreamType);
        var resolvedEventStreamId = ResolveEventStreamId(eventStreamId);
        var resolvedEventSourceType = ResolveEventSourceType(eventSourceType);
        using var span = _activitySource.Append(
            new(eventStoreName.Value, @namespace.Value, eventSequenceId.Value, resolvedEventSourceType.Value),
            _spanNames,
            _eventSourceIdTagging.ForSpan(eventSourceId.Value));

        try
        {
            correlationId ??= correlationIdAccessor.Current;
            if (concurrencyScope is null || concurrencyScope == ConcurrencyScope.NotSet)
            {
                concurrencyScope = await GetScopeFor(routing, eventSourceId, resolvedEventStreamType, resolvedEventStreamId, resolvedEventSourceType);
            }

            concurrencyScope = NormalizeConcurrencyScope(concurrencyScope);
            preparedEvent ??= await Prepare(@event);
            subject ??= preparedEvent.Subject;

            var eventType = preparedEvent.EventType;
            var content = preparedEvent.Content;
            var causation = causationManager.GetCurrentChain();
            var identity = identityProvider.GetCurrent();

            // Merge static tags from the event type with dynamic tags
            var submittedTags = CaptureSubmittedTags(preparedEvent.Tags.Concat(tags ?? []));
            var allTags = submittedTags.Distinct().ToList();

            var resolvedNamedTags = ResolveTags(eventSourceId, eventType, @event, namedTags);
            var request = new Contracts.Sequences.AppendRequest
            {
                EventStore = eventStoreName,
                Namespace = @namespace,
                EventSequenceId = eventSequenceId,
                EventSourceType = resolvedEventSourceType,
                EventSourceId = eventSourceId,
                EventStreamType = resolvedEventStreamType,
                EventStreamId = resolvedEventStreamId,
                CorrelationId = correlationId,
                EventType = eventType.ToSequencesContract(),
                Content = content,
                Causation = causation.ToSequencesContract(),
                CausedBy = identity.ToSequencesContract(),
                Tags = allTags,
                ConcurrencyScope = concurrencyScope.ToSequencesContract(),
                Occurred = ToWireOccurred(occurred),
                Subject = subject?.Value,
                EventSource = routing?.EventSource.Value
            };
            AppendResult clientResult;
            if (idempotencyKey is not null)
            {
                clientResult = await IdempotentAppendSupport.Wrap(() => AppendKeyed(request, idempotencyKey, resolvedNamedTags));
            }
            else
            {
                clientResult = await AppendUnkeyed(request, resolvedNamedTags);
            }

            var result = ResolveViolationMessages(clientResult) with
            {
                EventStore = eventStoreName,
                EventStoreNamespace = @namespace,
                EventSequenceId = eventSequenceId,
                EventTypes = [eventType],
                Observers = GetObservers()
            };

            // A key that was already appended did not write this attempt's event, so it is never notified as an append.
            var handler = result.WasAlreadyAppended ? null : _appendNotifications.Handler;
            if (handler is not null)
            {
                var context = EventContext.From(
                    eventStoreName,
                    @namespace,
                    eventType,
                    resolvedEventSourceType,
                    eventSourceId,
                    resolvedEventStreamType,
                    resolvedEventStreamId,
                    result.SequenceNumber,
                    correlationId,
                    occurred) with
                {
                    Causation = causation,
                    CausedBy = identity,
                    Tags = ToContextTags(allTags),
                    NamedTags = resolvedNamedTags,
                    Subject = subject ?? new Subject(eventSourceId.Value),
                    EventSource = routing?.EventSource ?? EventSourceName.NotSet
                };
                NotifyAppendedEvents(handler, [new AppendedEventWithResult(new AppendedEvent(context, @event), result) { SubmittedTags = submittedTags }]);
            }

            span?.Activity?.RecordAppendOutcome(result);
            return result;
        }
        catch (Exception ex)
        {
            span?.Activity?.RecordFailure(ex);
            throw;
        }
    }

    async Task<AppendResult> AppendUnkeyed(Contracts.Sequences.AppendRequest request, IReadOnlyList<NamedTag> resolvedNamedTags)
    {
        if (_namespaceBinding is not null) return (await AppendToBoundNamespace(request, resolvedNamedTags)).ToClient();

        var response = resolvedNamedTags.Count == 0
            ? await _servicesAccessor.Services.Sequences.Append(request).EnsureSuccess()
            : await _servicesAccessor.Services.Sequences.AppendWithNamedTags(new Contracts.Sequences.AppendWithNamedTagsRequest
            {
                EventStore = request.EventStore,
                Namespace = request.Namespace,
                EventSequenceId = request.EventSequenceId,
                EventSourceType = request.EventSourceType,
                EventSourceId = request.EventSourceId,
                EventStreamType = request.EventStreamType,
                EventStreamId = request.EventStreamId,
                CorrelationId = request.CorrelationId,
                EventType = request.EventType,
                Content = request.Content,
                Causation = request.Causation,
                CausedBy = request.CausedBy,
                Tags = request.Tags,
                NamedTags = resolvedNamedTags.Select(tag => tag.ToSequencesContract()).ToArray(),
                ConcurrencyScope = request.ConcurrencyScope,
                Occurred = request.Occurred,
                Subject = request.Subject,
                EventSource = request.EventSource
            }).EnsureSuccess();

        return response.ToClient();
    }

    async Task<AppendResult> AppendKeyed(Contracts.Sequences.AppendRequest request, IdempotencyKey idempotencyKey, IReadOnlyList<NamedTag> resolvedNamedTags)
    {
        if (_namespaceBinding is not null) return (await AppendOnceToBoundNamespace(request, idempotencyKey, resolvedNamedTags)).ToClient();

        var response = resolvedNamedTags.Count == 0
            ? await _servicesAccessor.Services.Sequences.AppendOnce(new Contracts.Sequences.AppendOnceRequest
            {
                EventStore = request.EventStore,
                Namespace = request.Namespace,
                EventSequenceId = request.EventSequenceId,
                EventSourceType = request.EventSourceType,
                EventSourceId = request.EventSourceId,
                EventStreamType = request.EventStreamType,
                EventStreamId = request.EventStreamId,
                CorrelationId = request.CorrelationId,
                EventType = request.EventType,
                Content = request.Content,
                Causation = request.Causation,
                CausedBy = request.CausedBy,
                Tags = request.Tags,
                ConcurrencyScope = request.ConcurrencyScope,
                Occurred = request.Occurred,
                Subject = request.Subject,
                EventSource = request.EventSource,
                IdempotencyKey = idempotencyKey.Value
            }).EnsureSuccess()
            : await _servicesAccessor.Services.Sequences.AppendOnceWithNamedTags(new Contracts.Sequences.AppendOnceWithNamedTagsRequest
            {
                EventStore = request.EventStore,
                Namespace = request.Namespace,
                EventSequenceId = request.EventSequenceId,
                EventSourceType = request.EventSourceType,
                EventSourceId = request.EventSourceId,
                EventStreamType = request.EventStreamType,
                EventStreamId = request.EventStreamId,
                CorrelationId = request.CorrelationId,
                EventType = request.EventType,
                Content = request.Content,
                Causation = request.Causation,
                CausedBy = request.CausedBy,
                Tags = request.Tags,
                NamedTags = resolvedNamedTags.Select(tag => tag.ToSequencesContract()).ToArray(),
                ConcurrencyScope = request.ConcurrencyScope,
                Occurred = request.Occurred,
                Subject = request.Subject,
                EventSource = request.EventSource,
                IdempotencyKey = idempotencyKey.Value
            }).EnsureSuccess();
        return response.ToClient();
    }

    async Task<AppendManyResult> AppendManyCore(
        EventSourceId eventSourceId,
        IEnumerable<object> events,
        IEnumerable<NamedTag> namedTags,
        EventStreamType? eventStreamType = default,
        EventStreamId? eventStreamId = default,
        EventSourceType? eventSourceType = default,
        CorrelationId? correlationId = default,
        IEnumerable<string>? tags = default,
        ConcurrencyScope? concurrencyScope = default,
        DateTimeOffset? occurred = default,
        Subject? subject = default,
        ResolvedEventRouting? routing = default,
        IdempotencyKey? idempotencyKey = default)
    {
        ExplicitConcurrencyScope.ValidateRoute(concurrencyScope, routing, ConcurrencyOptions);
        using var span = _activitySource.AppendMany(new(eventStoreName.Value, @namespace.Value, eventSequenceId.Value), _spanNames);

        try
        {
            var resolvedEventStreamType = ResolveEventStreamType(eventStreamType);
            var resolvedEventStreamId = ResolveEventStreamId(eventStreamId);
            var resolvedEventSourceType = ResolveEventSourceType(eventSourceType);
            var eventsList = events.ToList();
            var callNamedTags = NamedTagConverters.Merge([], namedTags);
            if (idempotencyKey is not null) IdempotentAppendSupport.Require(connection);

            if (concurrencyScope is null || concurrencyScope == ConcurrencyScope.NotSet)
            {
                concurrencyScope = await GetScopeFor(routing, eventSourceId, resolvedEventStreamType, resolvedEventStreamId, resolvedEventSourceType);
            }

            concurrencyScope = NormalizeConcurrencyScope(concurrencyScope);

            // Merge static tags from every event type in the batch with dynamic tags. AppendManyRequest carries one
            // shared Tags field for the whole batch rather than a per-event one, so per-event-type static tags are
            // unioned across the batch rather than scoped to just the event that declared them.
            var staticTags = eventsList.SelectMany(_ => _.GetType().GetTags()).Distinct();
            var submittedTags = CaptureSubmittedTags(staticTags.Concat(tags ?? []));

            // The legacy single-source batch contract cannot carry routing metadata. Use the existing
            // multi-source contract for explicit routes, retaining the batch-wide union of tags and scope.
            if (_namespaceBinding is not null || idempotencyKey is not null || routing is not null || resolvedEventSourceType != EventSourceType.Default || resolvedEventStreamType != EventStreamType.All || !resolvedEventStreamId.IsDefault)
            {
                return await AppendManyForEventSources(
                    eventsList.Select((@event, index) => new EventForEventSourceId(eventSourceId, @event)
                    {
                        IdempotencyKey = idempotencyKey?.ForIndex(index),
                        EventSourceType = resolvedEventSourceType,
                        EventStreamType = resolvedEventStreamType,
                        EventStreamId = resolvedEventStreamId,
                        EventSource = routing?.Definition.ClrType,
                        EventStream = routing?.Stream?.Name,
                        Occurred = occurred,
                        Subject = subject
                    }),
                    correlationId,
                    null,
                    new Dictionary<EventSourceId, ConcurrencyScope> { [eventSourceId] = concurrencyScope },
                    callNamedTags,
                    sharedSubmittedTags: submittedTags);
            }

            var eventsToAppend = new List<Contracts.Sequences.EventToAppend>(eventsList.Count);
            var eventNamedTags = new List<IReadOnlyList<NamedTag>>(eventsList.Count);
            foreach (var @event in eventsList)
            {
                var eventClrType = @event.GetType();
                ThrowIfUnknownEventType(eventTypes, eventClrType);

                var eventType = eventTypes.GetEventTypeFor(eventClrType);
                var content = (await eventSerializer.Serialize(@event)).ToJsonString();
                eventNamedTags.Add(ResolveTags(eventSourceId, eventType, @event, callNamedTags));
                eventsToAppend.Add(new Contracts.Sequences.EventToAppend
                {
                    EventType = eventType.ToSequencesContract(),
                    Content = content,
                    Subject = (subject ?? SubjectResolver.ResolveFrom(@event))?.Value
                });
            }

            var resolvedCorrelationId = correlationId ?? correlationIdAccessor.Current;
            var causation = causationManager.GetCurrentChain();
            var identity = identityProvider.GetCurrent();

            var request = new Contracts.Sequences.AppendManyRequest
            {
                EventStore = eventStoreName,
                Namespace = @namespace,
                EventSequenceId = eventSequenceId,
                EventSourceId = eventSourceId,
                Events = eventsToAppend,
                CorrelationId = resolvedCorrelationId,
                Tags = submittedTags.Distinct().ToList(),
                Occurred = ToWireOccurred(occurred),
                Causation = causation.ToSequencesContract(),
                CausedBy = identity.ToSequencesContract(),
                ConcurrencyScope = concurrencyScope.ToSequencesContract()
            };
            var response = eventNamedTags.TrueForAll(_ => _.Count == 0)
                ? await _servicesAccessor.Services.Sequences.AppendMany(request).EnsureSuccess()
                : await _servicesAccessor.Services.Sequences.AppendManyWithNamedTags(new Contracts.Sequences.AppendManyWithNamedTagsRequest
                {
                    EventStore = request.EventStore,
                    Namespace = request.Namespace,
                    EventSequenceId = request.EventSequenceId,
                    EventSourceId = request.EventSourceId,
                    Events = eventsToAppend.Select((_, index) => new Contracts.Sequences.EventToAppendWithNamedTags
                    {
                        EventType = _.EventType,
                        Content = _.Content,
                        Subject = _.Subject,
                        NamedTags = eventNamedTags[index].Select(tag => tag.ToSequencesContract()).ToArray()
                    }).ToArray(),
                    CorrelationId = request.CorrelationId,
                    Tags = request.Tags,
                    Occurred = request.Occurred,
                    Causation = request.Causation,
                    CausedBy = request.CausedBy,
                    ConcurrencyScope = request.ConcurrencyScope
                }).EnsureSuccess();

            var result = ResolveViolationMessages(response.ToClient()) with
            {
                EventStore = eventStoreName,
                EventStoreNamespace = @namespace,
                EventSequenceId = eventSequenceId,
                EventTypes = eventsToAppend.Select(_ => _.EventType.ToClient()).DistinctBy(_ => _.Id).ToArray(),
                AppendedEventTypes = eventsToAppend.Select(_ => _.EventType.ToClient()).ToArray(),
                Observers = GetObservers()
            };
            NotifyAppendMany(
                eventsList,
                eventsToAppend,
                resolvedCorrelationId,
                eventSourceId,
                resolvedEventSourceType,
                resolvedEventStreamType,
                resolvedEventStreamId,
                causation,
                identity,
                result,
                occurred,
                eventNamedTags,
                submittedTags);
            span?.Activity?.RecordAppendOutcome(result);
            return result;
        }
        catch (Exception ex)
        {
            span?.Activity?.RecordFailure(ex);
            throw;
        }
    }

    async Task<AppendManyResult> AppendManyCore(
        IEnumerable<EventForEventSourceId> events,
        IEnumerable<NamedTag> namedTags,
        CorrelationId? correlationId = default,
        IEnumerable<string>? tags = default,
        IEnumerable<KeyValuePair<EventSourceId, ConcurrencyScope>>? concurrencyScopes = default,
        ReadProtectionCommit? readProtectionCommit = null,
        IReadOnlyList<ScheduledEvent>? schedules = null,
        ReactorContext? returnedBy = null)
    {
        using var span = _activitySource.AppendMany(new(eventStoreName.Value, @namespace.Value, eventSequenceId.Value), _spanNames);

        try
        {
            var result = await AppendManyForEventSources(events, correlationId, tags, concurrencyScopes, namedTags, readProtectionCommit, schedules: schedules, returnedBy: returnedBy);
            span?.Activity?.RecordAppendOutcome(result);
            return result;
        }
        catch (Exception ex)
        {
            span?.Activity?.RecordFailure(ex);
            throw;
        }
    }

    AppendResult ToAppendResult(CorrelationId correlationId, EventSequenceNumber sequenceNumber, AppendManyResult batchResult, EventType eventType)
    {
        if (batchResult.IsSuccess)
        {
            return AppendResult.Success(correlationId, sequenceNumber) with
            {
                EventStore = eventStoreName,
                EventStoreNamespace = @namespace,
                EventSequenceId = eventSequenceId,
                ConcurrencyCheckPerformed = batchResult.ConcurrencyCheckPerformed,
                EventTypes = [eventType],
                Observers = GetObservers()
            };
        }

        return new AppendResult
        {
            CorrelationId = correlationId,
            EventStore = eventStoreName,
            EventStoreNamespace = @namespace,
            EventSequenceId = eventSequenceId,
            ConstraintViolations = batchResult.ConstraintViolations,
            ConcurrencyViolation = batchResult.ConcurrencyViolations.FirstOrDefault(),
            Errors = batchResult.Errors,
            ConcurrencyCheckPerformed = batchResult.ConcurrencyCheckPerformed,
            EventTypes = [eventType],
            Observers = GetObservers()
        };
    }

    /// <summary>
    /// Gets the observer service to carry on the append result, or <see langword="null"/> when the connection has none.
    /// </summary>
    /// <returns>The <see cref="Contracts.Observation.IObservers"/>, or <see langword="null"/> when the connection has no observer surface.</returns>
    /// <remarks>
    /// The in-process testing surfaces connect through a services implementation that has no observer surface and
    /// throws <see cref="NotSupportedException"/> for it, while appending itself must keep working there. The absence
    /// is therefore carried on the result rather than thrown here - and
    /// <see cref="Observation.AppendResultWaitForCompletionExtensions.WaitForCompletion"/> turns it into a
    /// <see cref="Observation.CannotWaitForObserverCompletion"/> at the point where it actually matters. A
    /// <see langword="null"/> here means "no observer surface exists", never "no observers were affected".
    /// </remarks>
    Contracts.Observation.IObservers? GetObservers()
    {
        try
        {
            return _servicesAccessor.Services.Observers;
        }
        catch (NotSupportedException)
        {
            // Deferred, not swallowed: waiting for completion fails by name instead of reporting success.
            return null;
        }
    }

    async Task<AppendManyResult> AppendManyForEventSources(
        IEnumerable<EventForEventSourceId> events,
        CorrelationId? correlationId,
        IEnumerable<string>? tags,
        IEnumerable<KeyValuePair<EventSourceId, ConcurrencyScope>>? concurrencyScopes,
        IEnumerable<NamedTag> namedTags,
        ReadProtectionCommit? readProtectionCommit = null,
        Contracts.Occurrences.EffectReceipt? effectReceipt = null,
        IReadOnlyList<ScheduledEvent>? schedules = null,
        ReactorContext? returnedBy = null,
        IReadOnlyList<string>? sharedSubmittedTags = null)
    {
        events = events.ToList();
        if (schedules is { Count: > 0 } && (effectReceipt is not null || events.Any(_ => _.IdempotencyKey is not null)))
        {
            throw new ScheduledAppendsNotSupported(GetType());
        }

        if (events.Any(_ => _.IdempotencyKey is not null))
        {
            if (effectReceipt is not null) throw new IdempotentAppendsNotSupported("with effect receipts");
            if (!IdempotentAppendSupport.IsBatchSupported(connection)) throw new IdempotentAppendsNotSupported();
        }

        concurrencyScopes = concurrencyScopes?.Select(_ => new KeyValuePair<EventSourceId, ConcurrencyScope>(_.Key, NormalizeConcurrencyScope(_.Value))).ToArray();
        if (readProtectionCommit is not null)
        {
            readProtectionCommit = readProtectionCommit with
            {
                Contributions = readProtectionCommit.Contributions.Select(_ => _.Kind is ReadProtectionContributionKind.Explicit or ReadProtectionContributionKind.Aggregate
                    ? new ReadProtectionContribution(_.Label, _.Kind, NormalizeConcurrencyScope(_.Scope), _.Target, _.Description, _.Intent)
                    : _).ToImmutableArray()
            };
        }
        var callNamedTags = namedTags.ToArray();
        var routings = new List<ResolvedEventRouting?>();
        var eventsList = events.Select(@event =>
        {
            var routing = @event.EventSource is null
                ? null
                : ResolvedEventRouting.Resolve(eventSources, @event.EventSource, @event.EventStream, @event.EventSourceType, @event.EventStreamType);
            routings.Add(routing);
            return ResolvedEventRouting.ResolveMetadata(@event, routing);
        }).ToList();
        var eventsToAppend = new List<Contracts.Sequences.EventForEventSourceId>(eventsList.Count);
        var effectiveNamedTags = eventsList
            .Select(_ => ResolveTags(_.EventSourceId, EventTagResolver.EventTypeFor(eventTypes, _.Event.GetType()), _.Event, NamedTagConverters.Merge(_.NamedTags, callNamedTags)))
            .ToArray();
        var causation = causationManager.GetCurrentChain();
        var eventCausations = eventsList.ConvertAll(@event => @event.Causation is null ? causation : causation.Add(@event.Causation));
        var submittedTags = new IReadOnlyList<string>[eventsList.Count];
        IReadOnlyList<string>? callTagsSnapshot = null;
        var callTags = SnapshotCallTags();

        for (var i = 0; i < eventsList.Count; i++)
        {
            var @event = eventsList[i];
            var eventClrType = @event.Event.GetType();
            ThrowIfUnknownEventType(eventTypes, eventClrType);
            var eventType = eventTypes.GetEventTypeFor(eventClrType);

            // Merge static tags from the event type with the event's own tags and the call-level dynamic tags
            var staticTags = eventClrType.GetTags();
            submittedTags[i] = sharedSubmittedTags ?? CaptureSubmittedTags(staticTags.Concat(@event.Tags).Concat(callTags));

            // A routed single-source batch still sends each event type's static tags first on the wire.
            var allTags = (sharedSubmittedTags is null ? submittedTags[i] : staticTags.Concat(sharedSubmittedTags)).Distinct().ToList();

            eventsToAppend.Add(new Contracts.Sequences.EventForEventSourceId
            {
                EventSourceId = @event.EventSourceId,
                EventSourceType = @event.EventSourceType,
                EventStreamType = @event.EventStreamType,
                EventStreamId = @event.EventStreamId,
                EventType = eventType.ToSequencesContract(),
                Content = (await eventSerializer.Serialize(@event.Event)).ToJsonString(),
                Tags = allTags,
                Occurred = ToWireOccurred(@event.Occurred),
                Subject = (@event.Subject ?? SubjectResolver.ResolveFrom(@event.Event))?.Value,
                Causation = @event.Causation is null ? null : eventCausations[i].ToSequencesContract(),
                EventSource = routings[i]?.EventSource.Value
            });
        }

        var resolvedCorrelationId = correlationId ?? correlationIdAccessor.Current;
        var resolvedConcurrencyScopes = await ResolveConcurrencyScopes(eventsList, routings, concurrencyScopes, readProtectionCommit);
        RequireConjunctionSupport(resolvedConcurrencyScopes);
        var identity = identityProvider.GetCurrent();

        var request = new Contracts.Sequences.AppendManyForEventSourcesRequest
        {
            EventStore = eventStoreName,
            Namespace = @namespace,
            EventSequenceId = eventSequenceId,
            Events = eventsToAppend,
            EffectReceipt = effectReceipt,
            CorrelationId = resolvedCorrelationId,
            Causation = causation.ToSequencesContract(),
            CausedBy = identity.ToSequencesContract(),
            ConcurrencyScopes = resolvedConcurrencyScopes
                .Select(_ => new Contracts.Sequences.EventSourceConcurrencyScope
                {
                    EventSourceId = _.Key,
                    Scope = NormalizeConcurrencyScope(_.Value).ToSequencesContract()
                })
                .ToList(),
            Schedules = schedules is { Count: > 0 } ? await ToScheduleContracts(schedules, callTags, callNamedTags) : null
        };
        var keys = ResolveBatchKeys(eventsList, request, returnedBy);

        Contracts.Sequences.AppendManyResponse? response = null;
        AppendManyResult clientResult;
        if (keys.Any(_ => _ is not null))
        {
            clientResult = await IdempotentAppendSupport.Wrap(() => AppendManyKeyed(request, eventsToAppend, effectiveNamedTags, keys));
        }
        else
        {
            response = await AppendManyUnkeyed(request, eventsToAppend, effectiveNamedTags);
            clientResult = response.ToClient();
        }

        var result = ResolveViolationMessages(clientResult) with
        {
            EventStore = eventStoreName,
            EventStoreNamespace = @namespace,
            EventSequenceId = eventSequenceId,
            EventTypes = eventsToAppend.Select(_ => _.EventType.ToClient()).DistinctBy(_ => _.Id).ToArray(),
            AppendedEventTypes = eventsToAppend.Select(_ => _.EventType.ToClient()).ToArray(),
            Observers = GetObservers(),
            EffectReceipt = effectReceipt is null || response is null ? null : EffectReceiptSupport.FromAppend(effectReceipt, response)
        };

        // A duplicate did not append this attempt's events. Never notify local observers as if it did.
        // Its result therefore reports no event types appended in this turn.
        if (response?.EffectAlreadyRecorded == true) return result with { EventTypes = [], AppendedEventTypes = [] };

        var handler = result.AllAlreadyAppended ? null : _appendNotifications.Handler;
        if (eventsList.Count > 0 && handler is not null)
        {
            var sequenceNumbers = result.SequenceNumbers.ToList();
            var outcomes = result.Outcomes.ToList();
            var allResults = new List<AppendedEventWithResult>(eventsList.Count);

            for (var i = 0; i < eventsList.Count; i++)
            {
                if (i < outcomes.Count && outcomes[i] != AppendOutcome.Appended) continue;

                var evt = eventsList[i];
                var eventClrType = evt.Event.GetType();
                var evtType = eventTypes.GetEventTypeFor(eventClrType);
                var sequenceNumber = result.IsSuccess && i < sequenceNumbers.Count
                    ? sequenceNumbers[i]
                    : EventSequenceNumber.Unavailable;

                var context = EventContext.From(
                    eventStoreName,
                    @namespace,
                    evtType,
                    evt.EventSourceType,
                    evt.EventSourceId,
                    evt.EventStreamType,
                    evt.EventStreamId,
                    sequenceNumber,
                    resolvedCorrelationId,
                    evt.Occurred) with
                {
                    Causation = eventCausations[i],
                    CausedBy = identity,
                    Tags = ToContextTags(eventsToAppend[i].Tags),
                    NamedTags = effectiveNamedTags[i],
                    Subject = new Subject(eventsToAppend[i].Subject ?? evt.EventSourceId.Value),
                    EventSource = routings[i]?.EventSource ?? EventSourceName.NotSet
                };

                allResults.Add(new AppendedEventWithResult(new AppendedEvent(context, evt.Event), ToAppendResult(resolvedCorrelationId, sequenceNumber, result, evtType))
                {
                    SubmittedTags = submittedTags[i]
                });
            }

            NotifyAppendedEvents(handler, allResults);
        }

        return result;

        IEnumerable<string> SnapshotCallTags()
        {
            // Defer the snapshot until the first event or schedule reaches its call tags.
            foreach (var tag in callTagsSnapshot ??= CaptureSubmittedTags(tags ?? []))
            {
                yield return tag;
            }
        }
    }

    IdempotencyKey?[] ResolveBatchKeys(
        IReadOnlyList<EventForEventSourceId> events,
        Contracts.Sequences.AppendManyForEventSourcesRequest request,
        ReactorContext? returnedBy)
    {
        if (returnedBy is not null)
        {
            var supportUndetermined = IdempotentAppendSupport.IsUndetermined(connection);
            var supportsKeys = IdempotentAppendSupport.IsBatchSupported(connection);
            var requiresUnkeyedGuards = IdempotentAppendSupport.RequiresUnkeyedGuards(connection, request);
            events = ReactorEffectKeys.Apply(
                returnedBy,
                events,
                supportsKeys,
                requiresUnkeyedGuards,
                supportUndetermined || IdempotentAppendSupport.IsUndetermined(connection));
        }
        else if (events.Any(_ => _.IdempotencyKey is not null) && IdempotentAppendSupport.RequiresUnkeyedGuards(connection, request))
        {
            throw new KeyedAppendGuardsNotSupported();
        }

        return events.Select(_ => _.IdempotencyKey).ToArray();
    }

    async Task<Contracts.Sequences.AppendManyResponse> AppendManyUnkeyed(
        Contracts.Sequences.AppendManyForEventSourcesRequest request,
        List<Contracts.Sequences.EventForEventSourceId> eventsToAppend,
        IReadOnlyList<NamedTag>[] effectiveNamedTags)
    {
        if (_namespaceBinding is not null) return await AppendManyToBoundNamespace(request, eventsToAppend, effectiveNamedTags);

        return effectiveNamedTags.All(_ => _.Count == 0)
            ? await _servicesAccessor.Services.Sequences.AppendManyForEventSources(request).EnsureSuccess()
            : await _servicesAccessor.Services.Sequences.AppendManyForEventSourcesWithNamedTags(new Contracts.Sequences.AppendManyForEventSourcesWithNamedTagsRequest
            {
                EventStore = request.EventStore,
                Namespace = request.Namespace,
                EventSequenceId = request.EventSequenceId,
                Events = eventsToAppend.Select((_, index) => new Contracts.Sequences.EventForEventSourceIdWithNamedTags
                {
                    EventSourceId = _.EventSourceId,
                    EventSourceType = _.EventSourceType,
                    EventStreamType = _.EventStreamType,
                    EventStreamId = _.EventStreamId,
                    EventType = _.EventType,
                    Content = _.Content,
                    Tags = _.Tags,
                    NamedTags = effectiveNamedTags[index].Select(tag => tag.ToSequencesContract()).ToArray(),
                    Occurred = _.Occurred,
                    Subject = _.Subject,
                    Causation = _.Causation,
                    EventSource = _.EventSource
                }).ToArray(),
                CorrelationId = request.CorrelationId,
                Tags = request.Tags,
                Causation = request.Causation,
                CausedBy = request.CausedBy,
                ConcurrencyScopes = request.ConcurrencyScopes,
                EffectReceipt = request.EffectReceipt,
                Schedules = request.Schedules
            }).EnsureSuccess();
    }

    async Task<IReadOnlyList<Contracts.Sequences.ScheduledEvent>> ToScheduleContracts(
        IReadOnlyList<ScheduledEvent> schedules,
        IEnumerable<string>? tags,
        IReadOnlyList<NamedTag> callNamedTags)
    {
        var contracts = new List<Contracts.Sequences.ScheduledEvent>(schedules.Count);
        foreach (var schedule in schedules)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(schedule.Key);
            var scheduled = schedule.Event;
            var routing = scheduled.EventSource is null
                ? null
                : ResolvedEventRouting.Resolve(eventSources, scheduled.EventSource, scheduled.EventStream, scheduled.EventSourceType, scheduled.EventStreamType);
            var resolved = ResolvedEventRouting.ResolveMetadata(scheduled, routing);
            var prepared = await Prepare(scheduled.Event);
            var causation = causationManager.GetCurrentChain();
            var namedTags = NamedTagConverters.Merge(scheduled.NamedTags, callNamedTags);
            contracts.Add(new Contracts.Sequences.ScheduledEvent
            {
                Key = schedule.Key,
                Due = schedule.Due,
                Event = new Contracts.Sequences.EventForEventSourceIdWithNamedTags
                {
                    EventSourceId = scheduled.EventSourceId,
                    EventSourceType = resolved.EventSourceType,
                    EventStreamType = resolved.EventStreamType,
                    EventStreamId = resolved.EventStreamId,
                    EventType = prepared.EventType.ToSequencesContract(),
                    Content = prepared.Content,
                    Tags = prepared.Tags.Concat(scheduled.Tags).Concat(tags ?? []).Distinct().ToList(),
                    NamedTags = ResolveTags(scheduled.EventSourceId, prepared.EventType, scheduled.Event, namedTags).Select(tag => tag.ToSequencesContract()).ToArray(),
                    Occurred = ToWireOccurred(scheduled.Occurred),
                    Subject = (scheduled.Subject ?? prepared.Subject)?.Value,
                    Causation = scheduled.Causation is null ? null : causation.Add(scheduled.Causation).ToSequencesContract(),
                    EventSource = routing?.EventSource.Value
                }
            });
        }

        return contracts;
    }

    async Task<AppendManyResult> AppendManyKeyed(
        Contracts.Sequences.AppendManyForEventSourcesRequest request,
        List<Contracts.Sequences.EventForEventSourceId> eventsToAppend,
        IReadOnlyList<NamedTag>[] effectiveNamedTags,
        IdempotencyKey?[] keys)
    {
        if (_namespaceBinding is not null) return await AppendManyOnceToBoundNamespace(request, eventsToAppend, effectiveNamedTags, keys);

        var response = effectiveNamedTags.All(_ => _.Count == 0)
            ? await _servicesAccessor.Services.Sequences.AppendManyOnce(new Contracts.Sequences.AppendManyOnceRequest
            {
                EventStore = request.EventStore,
                Namespace = request.Namespace,
                EventSequenceId = request.EventSequenceId,
                Events = eventsToAppend.Select((_, index) => new Contracts.Sequences.KeyedEventForEventSourceId
                {
                    Event = _,
                    IdempotencyKey = keys[index]?.Value ?? string.Empty
                }).ToArray(),
                CorrelationId = request.CorrelationId,
                Causation = request.Causation,
                CausedBy = request.CausedBy,
                ConcurrencyScopes = request.ConcurrencyScopes
            }).EnsureSuccess()
            : await _servicesAccessor.Services.Sequences.AppendManyOnceWithNamedTags(new Contracts.Sequences.AppendManyOnceWithNamedTagsRequest
            {
                EventStore = request.EventStore,
                Namespace = request.Namespace,
                EventSequenceId = request.EventSequenceId,
                Events = eventsToAppend.Select((_, index) => new Contracts.Sequences.KeyedEventForEventSourceIdWithNamedTags
                {
                    Event = new Contracts.Sequences.EventForEventSourceIdWithNamedTags
                    {
                        EventSourceId = _.EventSourceId,
                        EventSourceType = _.EventSourceType,
                        EventStreamType = _.EventStreamType,
                        EventStreamId = _.EventStreamId,
                        EventType = _.EventType,
                        Content = _.Content,
                        Tags = _.Tags,
                        NamedTags = effectiveNamedTags[index].Select(tag => tag.ToSequencesContract()).ToArray(),
                        Occurred = _.Occurred,
                        Subject = _.Subject,
                        Causation = _.Causation,
                        EventSource = _.EventSource
                    },
                    IdempotencyKey = keys[index]?.Value ?? string.Empty
                }).ToArray(),
                CorrelationId = request.CorrelationId,
                Causation = request.Causation,
                CausedBy = request.CausedBy,
                ConcurrencyScopes = request.ConcurrencyScopes
            }).EnsureSuccess();
        return response.ToClient();
    }

    async Task<IReadOnlyList<KeyValuePair<EventSourceId, ConcurrencyScope>>> ResolveConcurrencyScopes(
        IEnumerable<EventForEventSourceId> events,
        List<ResolvedEventRouting?> routings,
        IEnumerable<KeyValuePair<EventSourceId, ConcurrencyScope>>? concurrencyScopes,
        ReadProtectionCommit? readProtectionCommit = null)
    {
        var resolvedConcurrencyScopes = concurrencyScopes?.ToList() ?? [];
        var strategy = concurrencyScopeStrategies.GetFor(this);
        var routingByEvent = events.Select((@event, index) => (Event: @event, Routing: routings[index])).ToList();
        if (readProtectionCommit is not null)
        {
            var plan = await ReadProtectionRouting.Resolve(readProtectionCommit, routingByEvent, resolvedConcurrencyScopes, strategy, SupportsConjunctions());
            RequireConjunctionSupport(plan.Scopes);
            readProtectionCommit.Resolved(plan.Conditions);
            return plan.Scopes;
        }

        foreach (var eventsForEventSource in routingByEvent.GroupBy(_ => _.Event.EventSourceId))
        {
            if (resolvedConcurrencyScopes.Exists(_ => _.Key == eventsForEventSource.Key && _.Value != ConcurrencyScope.NotSet))
            {
                continue;
            }

            resolvedConcurrencyScopes.RemoveAll(_ => _.Key == eventsForEventSource.Key);
            var resolved = await DefinitionConcurrencyScopeResolver.Resolve(eventsForEventSource.Key, eventsForEventSource.ToList(), strategy);
            resolvedConcurrencyScopes.AddRange(resolved.Select(_ => new KeyValuePair<EventSourceId, ConcurrencyScope>(eventsForEventSource.Key, _)));
        }

        return resolvedConcurrencyScopes;
    }

    bool SupportsConjunctions() => connection is IKernelCapabilities capabilities && capabilities.CapabilitiesAreKnown &&
        capabilities.Capabilities.Contains(Contracts.Clients.KernelCapabilities.ConcurrencyScopeConjunctions);

    void RequireConjunctionSupport(IEnumerable<KeyValuePair<EventSourceId, ConcurrencyScope>> scopes)
    {
        if (SupportsConjunctions())
        {
            return;
        }
        var repeated = scopes.GroupBy(_ => _.Key.Value).FirstOrDefault(_ => _.Count() > 1);
        if (repeated is not null) throw new IncompatibleConcurrencyScopesForEventSource(repeated.First().Key, repeated.Select(_ => _.Value).ToArray());
    }

    async Task<ConcurrencyScope> GetScopeFor(
        ResolvedEventRouting? routing,
        EventSourceId eventSourceId,
        EventStreamType eventStreamType,
        EventStreamId eventStreamId,
        EventSourceType eventSourceType)
    {
        var strategy = concurrencyScopeStrategies.GetFor(this);
        var scope = routing is null
            ? await strategy.GetScope(eventSourceId, eventStreamType, eventStreamId, eventSourceType)
            : await strategy.GetScope(routing.Dimensions, eventSourceId, eventStreamType, eventStreamId, eventSourceType);
        return scope with { IssuedByStrategy = true };
    }

    ConcurrencyScope NormalizeConcurrencyScope(ConcurrencyScope scope) => ExplicitConcurrencyScope.Normalize(scope, ConcurrencyOptions, _logger);

    AppendResult ResolveViolationMessages(AppendResult result) => result with { ConstraintViolations = ResolveViolationMessages(result.ConstraintViolations) };
    AppendManyResult ResolveViolationMessages(AppendManyResult result) => result with { ConstraintViolations = ResolveViolationMessages(result.ConstraintViolations) };
    ImmutableList<ConstraintViolation> ResolveViolationMessages(IEnumerable<ConstraintViolation> violations) => violations.Select(constraints.ResolveMessageFor).ToImmutableList();

    void NotifyAppendMany(
        List<object> events,
        List<Contracts.Sequences.EventToAppend> eventsToAppend,
        CorrelationId correlationId,
        EventSourceId eventSourceId,
        EventSourceType eventSourceType,
        EventStreamType eventStreamType,
        EventStreamId eventStreamId,
        IImmutableList<Causation> causation,
        Identity identity,
        AppendManyResult result,
        DateTimeOffset? occurred,
        List<IReadOnlyList<NamedTag>> namedTags,
        IReadOnlyList<string> submittedTags)
    {
        var handler = _appendNotifications.Handler;
        if (events.Count == 0 || handler is null) return;

        var sequenceNumbers = result.SequenceNumbers.ToList();
        var results = new List<AppendedEventWithResult>(events.Count);

        for (var i = 0; i < events.Count; i++)
        {
            var eventClrType = events[i].GetType();
            var evtType = eventTypes.GetEventTypeFor(eventClrType);
            var sequenceNumber = result.IsSuccess && i < sequenceNumbers.Count
                ? sequenceNumbers[i]
                : EventSequenceNumber.Unavailable;

            var context = EventContext.From(
                eventStoreName,
                @namespace,
                evtType,
                eventSourceType,
                eventSourceId,
                eventStreamType,
                eventStreamId,
                sequenceNumber,
                correlationId,
                occurred) with
            {
                Causation = causation,
                CausedBy = identity,
                Tags = ToContextTags(submittedTags),
                NamedTags = namedTags[i],
                Subject = new Subject(eventsToAppend[i].Subject ?? eventSourceId.Value)
            };

            results.Add(new AppendedEventWithResult(new AppendedEvent(context, events[i]), ToAppendResult(correlationId, sequenceNumber, result, evtType))
            {
                SubmittedTags = submittedTags
            });
        }

        NotifyAppendedEvents(handler, results);
    }

    void NotifyAppendedEvents(Action<IEnumerable<AppendedEventWithResult>> handler, IEnumerable<AppendedEventWithResult> events)
    {
        try
        {
            handler(events);
        }
        catch (Exception exception)
        {
            _logger.AppendNotificationFailed(exception, eventSequenceId);
        }
    }
}
