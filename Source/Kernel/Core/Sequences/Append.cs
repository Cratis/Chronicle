// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Arc.Authorization;
using Cratis.Arc.Commands.ModelBound;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Grpc;
using Cratis.Chronicle.Security;

namespace Cratis.Chronicle.Sequences;

/// <summary>
/// Represents the command for appending a single event to an event sequence.
/// </summary>
/// <param name="EventStore">The event store the sequence belongs to.</param>
/// <param name="Namespace">The namespace within the event store.</param>
/// <param name="EventSequenceId">The event sequence to append to.</param>
/// <param name="EventSourceId">The event source the event belongs to.</param>
/// <param name="EventSourceType">The type of event source.</param>
/// <param name="EventStreamType">The stream type within the event source.</param>
/// <param name="EventStreamId">The stream within the stream type.</param>
/// <param name="EventType">The type of event being appended.</param>
/// <param name="Content">The content of the event, as serialized JSON.</param>
/// <param name="CorrelationId">Optional correlation identifier. Defaults to a new one when not provided.</param>
/// <param name="Tags">The tags to associate with the event.</param>
/// <param name="Occurred">Optional occurred time. If null, the server sets it to approximately the time of append.</param>
/// <param name="Subject">Optional subject identifying the compliance target for the event. Defaults to the event source.</param>
/// <param name="Causation">Optional caller-supplied causation chain. Defaults to the request causation when not provided.</param>
/// <param name="CausedBy">Optional identity for application callers. Chronicle users are always recorded as the current principal.</param>
/// <param name="ConcurrencyScope">Optional concurrency scope to validate the append against. Defaults to no check when not provided.</param>
/// <param name="EventSource">Optional name of the registered event source definition the event is appended through.</param>
/// <param name="EffectReceipt">Optional occurrence effect to commit atomically with this event.</param>
/// <param name="ExpectedIncarnation">Optional captured namespace identity. When supplied, the append must be fenced.</param>
/// <remarks>
/// Content travels as a JSON string rather than <see cref="JsonObject"/> because protobuf-net has no serializer for
/// that BCL type - it has no plain reflectable shape, so the gRPC contract generated from this command would produce
/// a field nothing can actually put on the wire.
/// </remarks>
[StoreAccess(StoreAccess.Append)]
[Command]
[BelongsTo(WellKnownServices.EventSequences)]
public record Append(
    EventStoreName EventStore,
    EventStoreNamespaceName Namespace,
    Concepts.EventSequences.EventSequenceId EventSequenceId,
    EventSourceId EventSourceId,
    EventSourceType EventSourceType,
    EventStreamType EventStreamType,
    EventStreamId EventStreamId,
    EventType EventType,
    string Content,
    Guid? CorrelationId = default,
    IEnumerable<string>? Tags = default,
    DateTimeOffset? Occurred = default,
    string? Subject = default,
    IEnumerable<Causation>? Causation = default,
    Identity? CausedBy = default,
    ConcurrencyScope? ConcurrencyScope = default,
    string? EventSource = default,
    Occurrences.EffectReceipt? EffectReceipt = default,
    NamespaceIncarnationId? ExpectedIncarnation = default)
{
    /// <summary>
    /// Handles the command by appending the event.
    /// </summary>
    /// <param name="grainFactory">The <see cref="IGrainFactory"/> to append through.</param>
    /// <param name="causation">The <see cref="RequestCausation"/> describing the request behind the append.</param>
    /// <param name="principalAccessor">The <see cref="ICurrentPrincipalAccessor"/> resolving who is appending.</param>
    /// <returns>The <see cref="AppendResult"/> describing the outcome, successful or not.</returns>
    /// <remarks>
    /// A rejected append (constraint or concurrency violation) is a normal, expected outcome of appending - not an
    /// exceptional condition - so it is reported on the returned <see cref="AppendResult"/> rather than thrown.
    /// </remarks>
    public Task<AppendResult> Handle(
        IGrainFactory grainFactory,
        RequestCausation causation,
        ICurrentPrincipalAccessor principalAccessor) => HandleWithNamedTags(grainFactory, causation, principalAccessor, []);

    /// <summary>
    /// Handles an append with validated named tags.
    /// </summary>
    /// <param name="grainFactory">The grain factory.</param>
    /// <param name="causation">The request causation.</param>
    /// <param name="principalAccessor">The current principal.</param>
    /// <param name="namedTags">The structured named tags.</param>
    /// <returns>The append result.</returns>
    internal Task<AppendResult> HandleWithNamedTags(
        IGrainFactory grainFactory,
        RequestCausation causation,
        ICurrentPrincipalAccessor principalAccessor,
        IReadOnlyCollection<Concepts.Events.NamedTag> namedTags)
    {
        if (EffectReceipt is not null)
        {
            return AppendReceipt(grainFactory, causation, principalAccessor, namedTags);
        }

        if (ExpectedIncarnation is not null)
        {
            return AppendBound(grainFactory, causation, principalAccessor, namedTags);
        }

        return AppendLegacy(grainFactory, causation, principalAccessor, namedTags);
    }

    Task<AppendResult> AppendLegacy(IGrainFactory grainFactory, RequestCausation causation, ICurrentPrincipalAccessor principalAccessor, IReadOnlyCollection<Concepts.Events.NamedTag> namedTags)
    {
        var eventSequence = grainFactory.GetEventSequence(EventSequenceId, EventStore, Namespace);
        var route = AppendRoute.Resolve(EventSourceType?.Value, EventStreamType?.Value, EventStreamId?.Value);
        var eventType = EventType.ToChronicle();
        var content = JsonNode.Parse(Content)!.AsObject();
        var correlationId = CorrelationId ?? Guid.NewGuid();
        var causationChain = Causation?.ToChronicle() ?? causation.GetCurrentChain();
        var identity = principalAccessor.Current.ResolveCausedBy(CausedBy);
        var tags = (Tags ?? []).Select(tag => (Tag)tag);
        var scope = ConcurrencyScope?.ToChronicle() ?? Concepts.EventSequences.Concurrency.ConcurrencyScope.None;
        var subject = string.IsNullOrWhiteSpace(Subject) ? null : new Subject(Subject);

        if (namedTags.Count == 0 && string.IsNullOrEmpty(EventSource))
        {
            return eventSequence.Append(route.SourceType, EventSourceId, route.StreamType, route.StreamId, eventType, content, correlationId, causationChain, identity, tags, scope, Occurred, subject).WithUnknownOutcome(correlationId);
        }

        var eventSource = string.IsNullOrEmpty(EventSource) ? null : new EventSourceName(EventSource);
        return eventSequence.Append(route.SourceType, EventSourceId, route.StreamType, route.StreamId, eventType, content, correlationId, causationChain, identity, tags, scope, Occurred, subject, namedTags, eventSource).WithUnknownOutcome(correlationId);
    }

    Task<AppendResult> AppendBound(IGrainFactory grainFactory, RequestCausation causation, ICurrentPrincipalAccessor principalAccessor, IReadOnlyCollection<Concepts.Events.NamedTag> namedTags)
    {
        var correlationId = CorrelationId ?? Guid.NewGuid();
        var eventSequence = grainFactory.GetEventSequence(EventSequenceId, EventStore, Namespace);
        var @event = CreateEvent(namedTags);
        var chain = Causation?.ToChronicle() ?? causation.GetCurrentChain();
        var identity = principalAccessor.Current.ResolveCausedBy(CausedBy);
        var scope = ConcurrencyScope?.ToChronicle() ?? Concepts.EventSequences.Concurrency.ConcurrencyScope.None;
        return NamespaceActivation.OnCurrentActivation(() => eventSequence.AppendToNamespace(ExpectedIncarnation!, @event, correlationId, chain, identity, scope)).WithUnknownOutcome(correlationId);
    }

    EventSequences.EventToAppend CreateEvent(IReadOnlyCollection<Concepts.Events.NamedTag> namedTags)
    {
        var route = AppendRoute.Resolve(EventSourceType?.Value, EventStreamType?.Value, EventStreamId?.Value);

        return new EventSequences.EventToAppend(
            route.SourceType,
            EventSourceId,
            route.StreamType,
            route.StreamId,
            EventType.ToChronicle(),
            (Tags ?? []).Select(tag => (Tag)tag),
            JsonNode.Parse(Content)!.AsObject(),
            Occurred,
            string.IsNullOrWhiteSpace(Subject) ? null : new Subject(Subject))
        {
            NamedTags = namedTags,
            EventSource = string.IsNullOrEmpty(EventSource) ? null : new EventSourceName(EventSource)
        };
    }

    async Task<AppendResult> AppendReceipt(IGrainFactory grainFactory, RequestCausation causation, ICurrentPrincipalAccessor principalAccessor, IReadOnlyCollection<Concepts.Events.NamedTag> namedTags)
    {
        var events = new[] { CreateEvent(namedTags) };
        var scopes = new Concepts.EventSequences.Concurrency.ConcurrencyScopes(new Dictionary<EventSourceId, Concepts.EventSequences.Concurrency.ConcurrencyScope>
        {
            [EventSourceId] = ConcurrencyScope?.ToChronicle() ?? Concepts.EventSequences.Concurrency.ConcurrencyScope.None
        });
        var correlationId = CorrelationId ?? Guid.NewGuid();
        var eventSequence = grainFactory.GetEventSequence(EventSequenceId, EventStore, Namespace);
        var chain = Causation?.ToChronicle() ?? causation.GetCurrentChain();
        var identity = principalAccessor.Current.ResolveCausedBy(CausedBy);
        var append = ExpectedIncarnation is { } incarnation
            ? NamespaceActivation.OnCurrentActivation(() => eventSequence.AppendManyWithEffectReceiptToNamespace(incarnation, events, correlationId, chain, identity, scopes, EffectReceipt!))
            : eventSequence.AppendManyWithEffectReceipt(events, correlationId, chain, identity, scopes, EffectReceipt!);
        var result = await append.WithUnknownOutcome(correlationId);

        return new AppendResult
        {
            CorrelationId = result.CorrelationId,
            SequenceNumber = result.SequenceNumbers.FirstOrDefault() ?? EventSequenceNumber.Unavailable,
            ConstraintViolations = result.ConstraintViolations,
            ConcurrencyViolation = result.ConcurrencyViolations.FirstOrDefault(),
            Errors = result.Errors,
            ConcurrencyCheckPerformed = result.ConcurrencyCheckPerformed,
            EffectReceipt = result.EffectReceipt,
            EffectAlreadyRecorded = result.EffectAlreadyRecorded
        };
    }
}
