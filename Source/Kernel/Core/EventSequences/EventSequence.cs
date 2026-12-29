// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Diagnostics;
using System.Dynamic;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Diagnostics.Identifiers;
using Cratis.Chronicle.Diagnostics.OpenTelemetry.Tracing;
using Cratis.Chronicle.Events.Constraints;
using Cratis.Chronicle.EventSequences.Concurrency;
using Cratis.Chronicle.EventSequences.Migrations;
using Cratis.Chronicle.EventSequences.Placement;
using Cratis.Chronicle.EventTypes;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Patterns;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Compliance;
using Cratis.Chronicle.Storage.Events.Constraints;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.EventSources;
using Cratis.Chronicle.Storage.EventTypes;
using Cratis.Chronicle.Storage.Identities;
using Cratis.Chronicle.Storage.Namespaces;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Chronicle.Supervision;
using Cratis.Metrics;
using Cratis.Monads;
using Cratis.Traces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Orleans.BroadcastChannel;
using Orleans.Providers;
using ReservedEventSequenceRules = Cratis.Chronicle.Sequences.ReservedEventSequenceRules;

namespace Cratis.Chronicle.EventSequences;

/// <summary>
/// Represents an implementation of <see cref="IEventSequence"/>.
/// </summary>
/// <param name="storage"><see cref="IStorage"/> for accessing the underlying storage.</param>
/// <param name="reservedEventSequenceIds">The active provider's reserved sequence names.</param>
/// <param name="constraintValidatorSetFactory"><see cref="IConstraintValidationFactory"/> for creating a set of constraint validators.</param>
/// <param name="eventTypeMigrations"><see cref="IEventTypeMigrations"/> for migrating events between generations.</param>
/// <param name="patternCapture">The pattern capture subscriptions to reconcile.</param>
/// <param name="meter">The meter to use for metrics.</param>
/// <param name="activitySource">The <see cref="IActivitySource{T}"/> for tracing.</param>
/// <param name="jsonComplianceManagerProvider"><see cref="IJsonSchemaMetadataManager"/> for handling compliance on events.</param>
/// <param name="expandoObjectConverter"><see cref="IExpandoObjectConverter"/> for converting between json and expando object.</param>
/// <param name="eventSerializer"><see cref="IEventSerializer"/> for serializing and deserializing events.</param>
/// <param name="eventHashCalculator"><see cref="IEventHashCalculator"/> for calculating event content hashes.</param>
/// <param name="storageErrorClassifier">The active provider's transient failure policy.</param>
/// <param name="options"><see cref="IOptions{T}"/> for <see cref="ChronicleOptions"/>.</param>
/// <param name="logger"><see cref="ILogger{T}"/> for logging.</param>
/// <param name="concurrencyValidatorLogger"><see cref="ILogger{T}"/> for the <see cref="ConcurrencyValidator"/> created per append.</param>
/// <param name="schemaCache">The effective protection schema cache.</param>
/// <param name="constraintIndexReplayLogger">The constraint replay logger.</param>
/// <param name="encryptionKeyStorage">The read-only key lookup used to compare keyed retries.</param>
/// <param name="timeProvider">The clock for default occurrence times and effect receipts; defaults to the system clock.</param>
/// <param name="supervisor">The optional <see cref="ISiloSupervisor"/> that reconciles the subscriptions of the event log after a silo departure.</param>
/// <param name="serviceProvider">Resolves the kernel serializer options, which store the schedules an append carries.</param>
[StorageProvider(ProviderName = WellKnownGrainStorageProviders.EventSequences)]
[EventSequencePlacement]
public partial class EventSequence(
    IStorage storage,
    IReservedEventSequenceIds reservedEventSequenceIds,
    IConstraintValidationFactory constraintValidatorSetFactory,
    IEventTypeMigrations eventTypeMigrations,
    IPatternCapture patternCapture,
    [FromKeyedServices(WellKnown.MeterName)] IMeter<EventSequence> meter,
    [FromKeyedServices(WellKnown.MeterName)] IActivitySource<EventSequence> activitySource,
    IJsonSchemaMetadataManager jsonComplianceManagerProvider,
    IExpandoObjectConverter expandoObjectConverter,
    IEventSerializer eventSerializer,
    IEventHashCalculator eventHashCalculator,
    IStorageErrorClassifier storageErrorClassifier,
    IOptions<ChronicleOptions> options,
    ILogger<EventSequence> logger,
    ILogger<ConcurrencyValidator> concurrencyValidatorLogger,
    IEventTypeSchemaCache schemaCache,
    ILogger<ConstraintIndexReplay>? constraintIndexReplayLogger = null,
    IEncryptionKeyStorage? encryptionKeyStorage = null,
    TimeProvider? timeProvider = null,
    ISiloSupervisor? supervisor = null,
    IServiceProvider? serviceProvider = null) : Grain<EventSequenceState>, IEventSequence, IOnBroadcastChannelSubscribed
{
    /// <summary>
    /// Caps collisions per append. Renumbering jumps past the committed tail, so a short race can clear
    /// without letting a persistent competing writer hold the grain turn indefinitely.
    /// </summary>
    internal const int MaxSequenceNumberCollisionAttempts = 10;

    /// <summary>
    /// Caps the reports of refused names, so a caller cycling through distinct names cannot grow memory or the log.
    /// </summary>
    static readonly BoundedReporter _reservedNameReports = new(8);

    readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;
    readonly IdentifierTelemetry _spanIdentifiers = new(options.Value.Telemetry);
    readonly HashSet<EventTypeId> _unspecifiedVisibilityWarned = [];
    IEventSequenceStorage? _eventSequenceStorage;
    IEventTypesStorage? _eventTypesStorage;
    IIdentityStorage? _identityStorage;
    IObserverDefinitionsStorage? _observerDefinitionsStorage;
    IClosedStreamsConstraintStorage? _closedStreamsStorage;
    EventSequenceId _eventSequenceId = EventSequenceId.Unspecified;
    EventSequenceKey _eventSequenceKey = EventSequenceKey.NotSet;
    EventSequenceMetrics? _metrics;
    IAppendedEventsQueues? _appendedEventsQueues;
    IConstraintValidation? _constraints;
    ConstraintsVersion _constraintsVersion = ConstraintsVersion.NotSet;
    bool _closedStreamsChanged;
    TimeSpan _constraintsVersionCheckInterval;
    long _lastConstraintsVersionCheck;
    int _statePersistenceInterval = 1;
    int _appendsSinceStateWrite;
    bool _stateWrittenSinceActivation;
    bool _mayWriteSequence = true;
    bool _namespaceEnsured;
    IEventSequenceStorage EventSequenceStorage => _eventSequenceStorage ??= storage.GetEventStore(_eventSequenceKey.EventStore).GetNamespace(_eventSequenceKey.Namespace).GetEventSequence(_eventSequenceId);
    IEventSourcesStorage EventSourcesStorage => storage.GetEventStore(_eventSequenceKey.EventStore).EventSources;
    IEventTypesStorage EventTypesStorage => _eventTypesStorage ??= storage.GetEventStore(_eventSequenceKey.EventStore).EventTypes;
    IIdentityStorage IdentityStorage => _identityStorage ??= storage.GetEventStore(_eventSequenceKey.EventStore).GetNamespace(_eventSequenceKey.Namespace).Identities;
    IObserverDefinitionsStorage ObserverStorage => _observerDefinitionsStorage ??= storage.GetEventStore(_eventSequenceKey.EventStore).Observers;
    IClosedStreamsConstraintStorage ClosedStreamsStorage => _closedStreamsStorage ??= storage.GetEventStore(_eventSequenceKey.EventStore).GetNamespace(_eventSequenceKey.Namespace).GetClosedStreamsConstraints(_eventSequenceId);
    ConcurrencyValidator ConcurrencyValidator => new(EventSequenceStorage, concurrencyValidatorLogger, State.MutationEpoch, BranchConcurrencyOrigin);
    IConstraints ConstraintsGrain => GrainFactory.GetGrain<IConstraints>(new ConstraintsKey(_eventSequenceKey.EventStore));
    ProtectedEventTypeMigrations ProtectedMigrations => new(EventTypesStorage, eventTypeMigrations, jsonComplianceManagerProvider, expandoObjectConverter);

    /// <inheritdoc/>
    public override async Task OnActivateAsync(CancellationToken cancellationToken)
    {
        _eventSequenceKey = EventSequenceKey.Parse(this.GetPrimaryKeyString());
        _activationIncarnation = State.ActivationIncarnation;
        _eventSequenceId = _eventSequenceKey.EventSequenceId;
        if (ReservedEventSequenceRules.MayBeReserved(reservedEventSequenceIds, _eventSequenceKey.EventStore, _eventSequenceKey.Namespace, _eventSequenceId))
        {
            _mayWriteSequence = false;
            if (_reservedNameReports.TryReport())
            {
                logger.RefusedReservedEventSequenceName(_eventSequenceKey.EventStore, _eventSequenceKey.Namespace, _eventSequenceId);
            }
        }
        _metrics = meter.BeginEventSequenceScope(_eventSequenceKey.EventStore, _eventSequenceKey.Namespace, options.Value.Telemetry.MetricNames);
        if (!_mayWriteSequence)
        {
            await base.OnActivateAsync(cancellationToken);
            return;
        }

        // Bootstrap ensures System/Default before registering its schemas and observers. Calling back
        // into Namespaces(System) here can deadlock when its Ensure is activating this sequence to append
        // NamespaceAdded. Activation never creates a namespace: a read, an observer subscribing or a restart waking
        // persisted observers all activate a sequence, and none of them may bring back a namespace that was removed
        // or never existed. Only an append creates it (see EnsureNamespaceForAppend).
        if (_eventSequenceKey.EventStore != EventStoreName.System || _eventSequenceKey.Namespace != EventStoreNamespaceName.Default || _eventSequenceId != EventSequenceId.System)
        {
            var namespaces = GrainFactory.GetGrain<INamespaces>(_eventSequenceKey.EventStore);
            var canonical = await namespaces.GetCanonical(_eventSequenceKey.Namespace);
            if (canonical is not null)
            {
                RefuseWhenCaseVariant(canonical);
                _namespaceEnsured = true;
            }
        }

        _appendedEventsQueues = GrainFactory.GetGrain<IAppendedEventsQueues>(_eventSequenceKey);

        // The version is read before the definitions, never after. The constraints grain only reports a new version
        // once the definitions behind it are persisted, so definitions read afterwards are at least that new; read the
        // other way round, a registration completing in between would leave stale validators behind a current version.
        _constraintsVersion = await ConstraintsGrain.GetVersion();
        _constraints = await constraintValidatorSetFactory.Create(_eventSequenceKey);

        // Deliberately not stamped as a completed check. A sequence does not only activate to append - a read, or
        // an observer subscribing to it, activates it just as well, and it can then sit idle while a client
        // finishes registering its artifacts. Treating the activation read as a completed check would let the
        // first append arriving inside the interval validate against the constraints as they were before that
        // registration, which is to say against no constraints at all on a store being set up for the first time.
        // Leaving it unset makes the first append re-check; the throttle applies to every append after it.
        _constraintsVersionCheckInterval = options.Value.Events.ConstraintsVersionCheckInterval;
        _lastConstraintsVersionCheck = 0;
        _statePersistenceInterval = Math.Max(1, options.Value.Events.StatePersistenceInterval);
        ConstraintIndexRepair = options.Value.ConstraintIndexRepair;

        if (IsBuiltInId(_eventSequenceId.Value))
        {
            await EventSequenceStorage.EnsureIndexes();
        }

        await base.OnActivateAsync(cancellationToken);
        await SettleInterruptedMutation();
        await InitializeConstraintIndexes();

        BeginReconciliation();
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Flushes any state accumulated since the last periodic write. The event tail can repair sequence numbers, but it
    /// cannot recover the mutation epoch. This callback awaits the write even after the kernel shutdown drain deadline:
    /// canceling a submitted storage request does not guarantee it won't commit after a newer activation saves its state.
    /// Orleans still enforces its own deactivation timeout.
    /// </remarks>
    public override async Task OnDeactivateAsync(DeactivationReason reason, CancellationToken cancellationToken)
    {
        EndNamespaceActivation();
        EndReconciliation();
        if (!await MayWriteAsync()) return;
        _constraintIndexRepairTimer?.Dispose();
        _constraintIndexRepairTimer = null;
        await SettleLiveDispatchBeforeDeactivation();
        DisposeSpillRetry();
        CatchUpSlots.Complete(this);
        _catchUpTracking = false;
        _catchUpReplay = null;
        _catchUpExcluded.Clear();
        if (_appendsSinceStateWrite > 0)
        {
            try
            {
                await WriteStateAsync();
            }
            catch (NamespaceCommitRejected)
            {
                // The namespace was removed or created again since this activation loaded. Its snapshot describes
                // the retired incarnation and is dropped; the next activation rebuilds its state from the event tail.
                logger.DroppedSnapshotOfRetiredNamespaceActivation(_eventSequenceKey);
            }

            _appendsSinceStateWrite = 0;
        }

        await base.OnDeactivateAsync(reason, cancellationToken);
    }

    /// <inheritdoc/>
    public Task OnSubscribed(IBroadcastChannelSubscription streamSubscription)
    {
        streamSubscription.Attach<ConstraintsChanged>(OnConstraintsChanged, OnConstraintsChangedError);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task Rehydrate() => Task.CompletedTask;

    /// <inheritdoc/>
    /// <remarks>Also clears the cached write admission so the next branch or rehearsal append checks the catalog.</remarks>
    public Task DrainAppends()
    {
        _branchConfirmed = DateTimeOffset.MinValue;
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The version is read first, since definitions read after it are at least as new, but published only once the
    /// validators are built. Should building them fail, the sequence keeps its previous version, so its next version
    /// check sees the change again and retries rather than taking the stale validators for current.
    /// </remarks>
    public async Task RefreshConstraints()
    {
        if (!await MayWriteAsync()) return;
        var version = await ConstraintsGrain.GetVersion();
        _constraints = await constraintValidatorSetFactory.Create(_eventSequenceKey);
        _constraintsVersion = version;
        _lastConstraintsVersionCheck = Stopwatch.GetTimestamp();
    }

    /// <inheritdoc/>
    public Task<EventSequenceNumber> GetNextSequenceNumber() => Task.FromResult(State.SequenceNumber);

    /// <inheritdoc/>
    public Task<EventSequenceNumber> GetTailSequenceNumber() => Task.FromResult(State.SequenceNumber - 1);

    /// <inheritdoc/>
    public Task<EventSequenceNumber> GetTailSequenceNumberForEventTypes(IEnumerable<EventType> eventTypes)
    {
        if (!_mayWriteSequence) return Task.FromResult(EventSequenceNumber.Unavailable);
        logger.GettingTailSequenceNumberForEventTypes(_eventSequenceKey.EventStore, _eventSequenceKey.Namespace, _eventSequenceId, eventTypes);

        var sequenceNumber = EventSequenceNumber.Unavailable;
        try
        {
            sequenceNumber = State.TailSequenceNumberPerEventType
                        .Where(_ => eventTypes.Any(e => e.Id == _.Key) && _.Value != EventSequenceNumber.Unavailable)
                        .Select(_ => _.Value)
                        .OrderDescending()
                        .FirstOrDefault();
        }
        catch (Exception ex)
        {
            logger.FailedGettingTailSequenceNumberForEventTypes(_eventSequenceKey.EventStore, _eventSequenceKey.Namespace, _eventSequenceId, eventTypes, ex);
        }

        sequenceNumber ??= EventSequenceNumber.Unavailable;
        logger.ResultForGettingTailSequenceNumberForEventTypes(_eventSequenceKey.EventStore, _eventSequenceKey.Namespace, _eventSequenceId, eventTypes, sequenceNumber);
        return Task.FromResult(sequenceNumber);
    }

    /// <inheritdoc/>
    public async Task<Result<EventSequenceNumber, GetSequenceNumberError>> GetNextSequenceNumberGreaterOrEqualTo(
        EventSequenceNumber sequenceNumber,
        IEnumerable<EventType>? eventTypes = null,
        EventSourceId? eventSourceId = null)
    {
        if (!_mayWriteSequence) return GetSequenceNumberError.NotFound;
        try
        {
            logger.GettingNextSequenceNumberGreaterOrEqualThan(_eventSequenceKey.EventStore, _eventSequenceKey.Namespace, _eventSequenceId, sequenceNumber, eventTypes ?? []);
            var result = await EventSequenceStorage.GetNextSequenceNumberGreaterOrEqualThan(sequenceNumber, eventTypes, eventSourceId);
            logger.NextSequenceNumberGreaterOrEqualThan(_eventSequenceKey.EventStore, _eventSequenceKey.Namespace, _eventSequenceId, sequenceNumber, eventTypes ?? [], result);
            return result == EventSequenceNumber.Unavailable ? GetSequenceNumberError.NotFound : result;
        }
        catch (Exception ex)
        {
            logger.FailedGettingNextSequenceNumberGreaterOrEqualThan(_eventSequenceKey.EventStore, _eventSequenceKey.Namespace, _eventSequenceId, sequenceNumber, eventTypes ?? [], ex);
            return GetSequenceNumberError.StorageError;
        }
    }

    /// <inheritdoc/>
    public async Task<AppendResult> Append(
        EventSourceId eventSourceId,
        object @event,
        CorrelationId? correlationId = null,
        IEnumerable<Causation>? causation = null,
        Identity? causedBy = null,
        IEnumerable<Tag>? tags = null,
        EventSourceType? eventSourceType = null,
        EventStreamType? eventStreamType = null,
        EventStreamId? eventStreamId = null)
    {
        if (!await MayAppendAsync()) throw new ReservedEventSequenceName(_eventSequenceId);
        var content = eventSerializer.Serialize(@event);
        var eventType = @event.GetType().GetEventType();

        correlationId ??= CorrelationId.New();
        causation ??= [];
        tags ??= [];

        if (causedBy is null && RequestContext.Get(WellKnownKeys.UserIdentity) is string userSubject)
        {
            if (string.IsNullOrWhiteSpace(userSubject))
            {
                throw new Sequences.AuthenticatedUserHasNoSubject();
            }

            var userName = RequestContext.Get(WellKnownKeys.UserName) as string;
            var userPreferredUserName = RequestContext.Get(WellKnownKeys.UserPreferredUserName) as string;
            causedBy = new Identity(
                userSubject,
                string.IsNullOrWhiteSpace(userName) ? userSubject : userName,
                string.IsNullOrWhiteSpace(userPreferredUserName) ? userSubject : userPreferredUserName);
        }

        causedBy ??= Identity.System;

        return await Append(
            eventSourceType ?? EventSourceType.Default,
            eventSourceId,
            eventStreamType ?? EventStreamType.All,
            eventStreamId ?? EventStreamId.Default,
            eventType,
            content,
            correlationId,
            causation,
            causedBy,
            tags,
            ConcurrencyScope.None);
    }

    /// <inheritdoc/>
    public async Task<AppendResult> Append(
        EventSourceType eventSourceType,
        EventSourceId eventSourceId,
        EventStreamType eventStreamType,
        EventStreamId eventStreamId,
        EventType eventType,
        JsonObject content,
        CorrelationId correlationId,
        IEnumerable<Causation> causation,
        Identity causedBy,
        IEnumerable<Tag> tags,
        ConcurrencyScope concurrencyScope,
        DateTimeOffset? occurred = null,
        Subject? subject = null)
    {
        if (!await MayAppendAsync()) throw new ReservedEventSequenceName(_eventSequenceId);
        return await Append(eventSourceType, eventSourceId, eventStreamType, eventStreamId, eventType, content, correlationId, causation, causedBy, tags, concurrencyScope, occurred, subject, []);
    }

    /// <inheritdoc/>
    public async Task<AppendResult> Append(
        EventSourceType eventSourceType,
        EventSourceId eventSourceId,
        EventStreamType eventStreamType,
        EventStreamId eventStreamId,
        EventType eventType,
        JsonObject content,
        CorrelationId correlationId,
        IEnumerable<Causation> causation,
        Identity causedBy,
        IEnumerable<Tag> tags,
        ConcurrencyScope concurrencyScope,
        DateTimeOffset? occurred,
        Subject? subject,
        IReadOnlyCollection<NamedTag> namedTags,
        EventSourceName? eventSource = null)
    {
        if (!await MayAppendAsync()) throw new ReservedEventSequenceName(_eventSequenceId);
        return await AppendValidated(eventSourceType, eventSourceId, eventStreamType, eventStreamId, eventType, content, correlationId, causation, causedBy, tags, concurrencyScope, occurred, subject, namedTags, eventSource);
    }

    /// <inheritdoc/>
    public async Task<AppendManyResult> AppendMany(
        IEnumerable<EventToAppend> events,
        CorrelationId correlationId,
        IEnumerable<Causation> causation,
        Identity causedBy,
        ConcurrencyScopes concurrencyScopes)
    {
        if (!await MayAppendAsync()) throw new ReservedEventSequenceName(_eventSequenceId);
        return await AppendManyValidated(events, correlationId, causation, causedBy, concurrencyScopes);
    }

    /// <inheritdoc/>
    public async Task Revise(
        EventSequenceNumber sequenceNumber,
        EventType eventType,
        JsonObject content,
        CorrelationId correlationId,
        IEnumerable<Causation> causation,
        Identity causedBy)
    {
        if (!await MayAppendAsync()) throw new ReservedEventSequenceName(_eventSequenceId);
        if (string.Equals(_eventSequenceKey.EventStore.Value, EventStoreName.System.Value, StringComparison.OrdinalIgnoreCase))
        {
            throw new SystemEventStoreEventsAreImmutable();
        }
        logger.Revising(
            _eventSequenceKey.EventStore,
            _eventSequenceKey.Namespace,
            eventType,
            _eventSequenceId,
            sequenceNumber);

        await EnsureNotHeldByOrigin(sequenceNumber);
        var @event = await EventSequenceStorage.GetEventAt(sequenceNumber);
        if (@event.Context.EventType.Id != eventType.Id)
        {
            throw new InvalidRevisionEventType(sequenceNumber, @event.Context.EventType.Id, eventType.Id);
        }

        var eventSchema = await EventTypesStorage.GetFor(eventType.Id, eventType.Generation);
        var protectionSchema = await schemaCache.GetProtectionSchemaFor(_eventSequenceKey.EventStore, eventType.Id, eventType.Generation, eventSchema.Schema);
        var (contentAsExpandoObject, _) = await MakeEventCompliant(@event.Context.EventSourceId, protectionSchema, content, @event.Context.Subject);
        var hash = eventHashCalculator.Calculate(eventType.Id, @event.Context.EventSourceId, contentAsExpandoObject);

        if (!await MayAppendAsync()) throw new ReservedEventSequenceName(_eventSequenceId);
        await PrepareConstraintIndexesForRevision(@event);
        var revisedBy = await IdentityStorage.GetFor(causedBy.WithoutDuplicates());
        await Mutating(() => EventSequenceStorage.Revise(
            sequenceNumber,
            eventType,
            correlationId,
            CausationForStorage(WithRetainedProvenance(causation, @event)),
            revisedBy,
            DateTimeOffset.UtcNow,
            contentAsExpandoObject,
            hash));

        await ReplayForContentMutation(@event.Context.EventSourceId, [@event.Context.EventType]);
        await ReachRehearsalsAndBranches(@event.Context.EventSourceId, [@event.Context.EventType], sequenceNumber);
    }

    /// <inheritdoc/>
    public async Task Redact(
        EventSequenceNumber sequenceNumber,
        RedactionReason reason,
        CorrelationId correlationId,
        IEnumerable<Causation> causation,
        Identity causedBy)
    {
        if (!await MayAppendAsync()) throw new ReservedEventSequenceName(_eventSequenceId);
        if (string.Equals(_eventSequenceKey.EventStore.Value, EventStoreName.System.Value, StringComparison.OrdinalIgnoreCase))
        {
            throw new SystemEventStoreEventsAreImmutable();
        }
        logger.Redacting(
            _eventSequenceKey.EventStore,
            _eventSequenceKey.Namespace,
            _eventSequenceId,
            sequenceNumber);

        if (!await MayAppendAsync()) throw new ReservedEventSequenceName(_eventSequenceId);
        var redactedBy = await IdentityStorage.GetFor(causedBy.WithoutDuplicates());
        if (BranchScope.IsScoped(_eventSequenceKey.Namespace))
        {
            await EnsureNotHeldByOrigin(sequenceNumber);
            causation = WithRetainedProvenance(causation, await EventSequenceStorage.GetEventAt(sequenceNumber));
        }

        var affectedEvent = await Mutating(() => EventSequenceStorage.Redact(
            sequenceNumber,
            reason,
            correlationId,
            CausationForStorage(causation),
            redactedBy,
            DateTimeOffset.UtcNow));

        // Storage returns the event with EventType.Id == Redaction (i.e. "EventRedacted") when
        // it short-circuits the mutation because the event was already redacted. Rewinding for
        // that synthetic type would replay observers subscribed to EventRedacted for a redaction
        // that already triggered its own rewind — causing duplicate EventRedacted notifications
        // when the same redaction is dispatched through more than one path (for example the
        // production Service.Redact + EventSequencesReactor path racing with an integration
        // fixture that calls EventSequence.Redact directly).
        if (affectedEvent.Context.EventType.Id == GlobalEventTypes.Redaction)
        {
            return;
        }

        await ReplayForContentMutation(affectedEvent.Context.EventSourceId, [affectedEvent.Context.EventType]);
        await ReachRehearsalsAndBranches(affectedEvent.Context.EventSourceId, [affectedEvent.Context.EventType], sequenceNumber);
    }

    /// <inheritdoc/>
    public async Task Redact(
        EventSourceId eventSourceId,
        RedactionReason reason,
        IEnumerable<EventType> eventTypes,
        CorrelationId correlationId,
        IEnumerable<Causation> causation,
        Identity causedBy)
    {
        if (!await MayAppendAsync()) throw new ReservedEventSequenceName(_eventSequenceId);
        if (string.Equals(_eventSequenceKey.EventStore.Value, EventStoreName.System.Value, StringComparison.OrdinalIgnoreCase))
        {
            throw new SystemEventStoreEventsAreImmutable();
        }
        logger.RedactingMultiple(
            _eventSequenceKey.EventStore,
            _eventSequenceKey.Namespace,
            _eventSequenceId,
            eventSourceId,
            eventTypes);

        if (!await MayAppendAsync()) throw new ReservedEventSequenceName(_eventSequenceId);
        var redactedBy = await IdentityStorage.GetFor(causedBy.WithoutDuplicates());
        var affectedEventTypes = BranchScope.IsScoped(_eventSequenceKey.Namespace)
            ? await RedactInScope(eventSourceId, reason, eventTypes, correlationId, causation, redactedBy)
            : await Mutating(() => EventSequenceStorage.Redact(
                eventSourceId,
                reason,
                eventTypes,
                correlationId,
                CausationForStorage(causation),
                redactedBy,
                DateTimeOffset.UtcNow));
        await ReplayForContentMutation(eventSourceId, affectedEventTypes);
        await ReachRehearsalsAndBranches(eventSourceId, affectedEventTypes);
    }

    /// <inheritdoc/>
    public async Task<Result<EventSequenceNumber, CompleteStreamError>> CompleteStream(EventStreamType eventStreamType, EventStreamId eventStreamId)
    {
        if (!await MayAppendAsync()) throw new ReservedEventSequenceName(_eventSequenceId);
        return await CompleteStream(new ClosedStreamScope(
            EventStreamType: eventStreamType.Value.Length == 0 ? EventStreamType.All : eventStreamType,
            EventStreamId: eventStreamId.Value.Length == 0 ? EventStreamId.Default : eventStreamId));
    }

    /// <inheritdoc/>
    public async Task<Result<EventSequenceNumber, CompleteStreamError>> CompleteStream(ClosedStreamScope scope, EventSequenceNumber? expectedTailSequenceNumber = default)
    {
        if (!await MayAppendAsync()) throw new ReservedEventSequenceName(_eventSequenceId);
        scope = scope.Normalized();
        if (scope.IsEmpty) return CompleteStreamError.EmptyScope;
        if (scope.IsDefaultStreamOnly) return CompleteStreamError.DefaultStreamCannotBeCompleted;

        var closures = await ClosedStreamsStorage.GetCovering(scope, await ClosedStreamsStorage.GetDimensionsInUse());
        if (closures.Any(closure => closure.Owner == ClosedStreamOwner.Manual)) return CompleteStreamError.AlreadyCompleted;

        if (expectedTailSequenceNumber is not null && await GetScopeTail(scope) != expectedTailSequenceNumber)
        {
            return CompleteStreamError.ExpectedTailMismatch;
        }

        var sequenceNumber = State.SequenceNumber == EventSequenceNumber.First ? EventSequenceNumber.Unavailable : State.SequenceNumber - 1;
        await ClosedStreamsStorage.Close(new(scope, ClosedStreamOwner.Manual, sequenceNumber, DateTimeOffset.UtcNow));
        _closedStreamsChanged = true;

        return sequenceNumber;
    }

    /// <inheritdoc/>
    public Task<bool> IsStreamCompleted(EventStreamType eventStreamType, EventStreamId eventStreamId) =>
        IsStreamCompleted(new ClosedStreamScope(
            EventStreamType: eventStreamType.Value.Length == 0 ? EventStreamType.All : eventStreamType,
            EventStreamId: eventStreamId.Value.Length == 0 ? EventStreamId.Default : eventStreamId));

    /// <inheritdoc/>
    public async Task<bool> IsStreamCompleted(ClosedStreamScope scope) =>
        _mayWriteSequence && (await ClosedStreamsStorage.GetCovering(scope, await ClosedStreamsStorage.GetDimensionsInUse())).Any();

    /// <inheritdoc/>
    public async Task<Result<Sequences.ReopenStreamScopeError>> ReopenCompletedStream(ClosedStreamScope scope, string reason, CorrelationId correlationId, IEnumerable<Causation> causation, Identity causedBy)
    {
        if (!await MayAppendAsync()) throw new ReservedEventSequenceName(_eventSequenceId);
        scope = scope.Normalized();
        var exactClosures = (await ClosedStreamsStorage.GetAll()).Where(closure => closure.Scope == scope).ToArray();
        if (!exactClosures.Any(closure => closure.Owner == ClosedStreamOwner.Manual))
        {
            return exactClosures.Length > 0 ? Sequences.ReopenStreamScopeError.ClosedByEvent : Sequences.ReopenStreamScopeError.NotCompleted;
        }

        var audit = new Events.EventSequences.StreamScopeReopened(_eventSequenceId, scope.EventSourceId?.Value, scope.EventSourceType?.Value, scope.EventStreamType?.Value, scope.EventStreamId?.Value, reason);
        var systemSequence = _eventSequenceId == EventSequenceId.System
            ? this
            : GrainFactory.GetSystemEventSequence(_eventSequenceKey.EventStore, _eventSequenceKey.Namespace);
        var appended = await systemSequence.Append((EventSourceId)_eventSequenceId.Value, audit, correlationId, causation, causedBy);
        if (!appended.IsSuccess) throw new Sequences.ReopenStreamScopeAuditFailed();
        if (!await ClosedStreamsStorage.Reopen(ClosedStreamOwner.Manual, scope)) return Sequences.ReopenStreamScopeError.NotCompleted;
        _closedStreamsChanged = true;

        return Result<Sequences.ReopenStreamScopeError>.Success();
    }

    /// <summary>
    /// Read the exact scope tail, preserving sentinel values as participating dimensions.
    /// </summary>
    /// <param name="scope">The normalized scope.</param>
    /// <returns>The matching tail, or unavailable when empty.</returns>
    internal async Task<EventSequenceNumber> GetScopeTail(ClosedStreamScope scope)
    {
        // Storage read criteria treat All/Default as wildcards. A closure treats them as real values,
        // so sentinel scopes need an exact check on the returned event contexts.
        if (scope.EventStreamType != EventStreamType.All && scope.EventStreamId?.Value != EventStreamId.Default && scope.EventSourceType != EventSourceType.Default)
        {
            return await EventSequenceStorage.GetTailSequenceNumber(eventSourceId: scope.EventSourceId, eventSourceType: scope.EventSourceType, eventStreamId: scope.EventStreamId, eventStreamType: scope.EventStreamType);
        }

        using var cursor = await EventSequenceStorage.GetFromSequenceNumber(EventSequenceNumber.First, scope.EventSourceId, scope.EventSourceType, scope.EventStreamType, scope.EventStreamId);
        var tail = EventSequenceNumber.Unavailable;
        while (await cursor.MoveNext())
        {
            foreach (var @event in cursor.Current.Where(@event => scope.Covers(new(@event.Context.EventSourceId, @event.Context.EventSourceType, @event.Context.EventStreamType, @event.Context.EventStreamId))))
            {
                if (tail == EventSequenceNumber.Unavailable || @event.Context.SequenceNumber > tail) tail = @event.Context.SequenceNumber;
            }
        }

        return tail;
    }

    /// <summary>
    /// Append a set of already validated and compliant events to storage — numbering the batch,
    /// recovering from duplicate sequence numbers by re-numbering and resubmitting, and advancing
    /// <see cref="EventSequenceState.SequenceNumber"/> only after the batch has been durably appended.
    /// </summary>
    /// <param name="validatedEvents">The validated and compliant events to append, each with its <see cref="ConstraintValidationContext"/>.</param>
    /// <param name="correlationId">The <see cref="CorrelationId"/> for the append.</param>
    /// <param name="causation">The <see cref="Causation"/> chain for the append.</param>
    /// <param name="causedByChain">The chain of <see cref="IdentityId"/> that caused the append.</param>
    /// <param name="effectReceipt">Optional occurrence effect to commit with the batch.</param>
    /// <param name="schedules">The scheduled appends committed with the events, when the append carries any.</param>
    /// <returns>The <see cref="AppendManyResult"/> describing the outcome.</returns>
    /// <remarks>
    /// The sequence numbers are computed against a local running value and only committed to
    /// <see cref="EventSequenceState.SequenceNumber"/> after a successful storage append — mirroring the
    /// single-event path, which advances the state after append. This means a thrown (non-duplicate)
    /// storage error leaves the in-memory sequence number untouched, avoiding a permanent gap and a tail
    /// that points at an event which was never persisted. On a <see cref="DuplicateEventSequenceNumber"/>
    /// the whole batch is re-numbered from the reported next-available number before resubmission, so the
    /// retry can make progress instead of resubmitting the same colliding numbers forever.
    /// </remarks>
    internal async Task<AppendManyResult> AppendManyToStorage(
        IReadOnlyList<(EventToAppend Event, ExpandoObject CompliantEvent, JsonObject CompliantContent, ConstraintValidationContext ConstraintContext)> validatedEvents,
        CorrelationId correlationId,
        IEnumerable<Causation> causation,
        IEnumerable<IdentityId> causedByChain,
        Occurrences.EffectReceipt? effectReceipt = null,
        ScheduledAppendBatch? schedules = null)
    {
        var (eventsToAppend, constraintContexts) = await BuildStorageBatch(validatedEvents, correlationId, causation, causedByChain);
        var appendResult = await AppendBatchToStorage(eventsToAppend, correlationId, effectReceipt, schedules);
        if (appendResult.TryGetError(out var retryFailure)) return retryFailure;
        var recordedReceipt = effectReceipt is null ? null : await EffectReceiptStorage.GetEffectReceipt(ReceiptId(effectReceipt));

        var (appendedEventsList, unsettled) = await SettleAppendedBatch(appendResult.GetResult().ToList(), eventsToAppend, correlationId, effectReceipt);
        if (unsettled is not null) return unsettled;

        // Commit the next slot only once the durable acknowledgment is complete. Receipt retries
        // use this position to distinguish a commit-before-ack from a range already accounted for.
        if (eventsToAppend.Count > 0)
        {
            State.SequenceNumber = eventsToAppend[^1].SequenceNumber.Next();
        }

        if (appendedEventsList.Count > 0)
        {
            await CompleteConfirmedAppend(
                appendedEventsList,
                constraintContexts.Zip(eventsToAppend, (constraintContext, eventToAppend) => (constraintContext, eventToAppend.SequenceNumber)));
        }

        return new AppendManyResult
        {
            CorrelationId = correlationId,
            SequenceNumbers = appendedEventsList.Select(@event => @event.Context.SequenceNumber).ToImmutableList(),
            EffectReceipt = recordedReceipt is null ? null : Occurrences.EffectReceiptConverters.ToDetails(recordedReceipt),
            Schedules = schedules is null ? [] : await ResultsOfConfirmed(schedules)
        };
    }

    static bool IsTemporaryKeyFenceFailure(Exception exception) => exception switch
    {
        SchemaMetadataActionFailed { InnerException: { } cause } => IsTemporaryKeyFenceFailure(cause),
        EncryptionKeyFenceUnavailable { IsTemporary: true } or EncryptionKeyStorageUnavailable { IsTemporary: true } or EncryptionKeyStoreNotResponding => true,
        _ => false
    };

    /// <summary>
    /// Creates the namespace when it does not exist yet. Every append path calls it, so the first append is what brings a
    /// namespace into being, never an activation.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    async Task EnsureNamespaceForAppend()
    {
        if (_namespaceEnsured) return;
        if (_eventSequenceKey.EventStore == EventStoreName.System && _eventSequenceKey.Namespace == EventStoreNamespaceName.Default && _eventSequenceId == EventSequenceId.System)
        {
            _namespaceEnsured = true;
            return;
        }

        var canonical = await GrainFactory.GetGrain<INamespaces>(_eventSequenceKey.EventStore).EnsureCanonical(_eventSequenceKey.Namespace);
        RefuseWhenCaseVariant(canonical);
        _namespaceEnsured = true;
    }

    void RefuseWhenCaseVariant(EventStoreNamespaceName canonical)
    {
        if (string.Equals(canonical.Value, _eventSequenceKey.Namespace.Value, StringComparison.Ordinal)) return;
        logger.RefusedCaseVariant(_eventSequenceKey.Namespace.Value, _eventSequenceKey.EventStore.Value, canonical.Value);
        throw new NamespaceIsCaseVariant(_eventSequenceKey.EventStore, _eventSequenceKey.Namespace, canonical);
    }

    async Task<(List<EventToAppendToStorage> Events, List<ConstraintValidationContext> ConstraintContexts)> BuildStorageBatch(
        IReadOnlyList<(EventToAppend Event, ExpandoObject CompliantEvent, JsonObject CompliantContent, ConstraintValidationContext ConstraintContext)> validatedEvents,
        CorrelationId correlationId,
        IEnumerable<Causation> causation,
        IEnumerable<IdentityId> causedByChain,
        List<(CorrelationId? CorrelationId, IEnumerable<IdentityId>? CausedBy)>? perEvent = null)
    {
        var eventsToAppend = new List<EventToAppendToStorage>();
        var constraintContexts = new List<ConstraintValidationContext>();
        var watermark = await BranchWatermark();

        var nextSequenceNumber = State.SequenceNumber;
        foreach (var (eventToAppend, compliantEvent, compliantContent, constraintContext) in validatedEvents)
        {
            constraintContexts.Add(constraintContext);
            var subject = eventToAppend.Subject?.IsSet == true ? eventToAppend.Subject.Value : eventToAppend.EventSourceId.Value;
            var migratedContent = await ProtectedMigrations.MigratePlaintext(_eventSequenceKey.EventStore, _eventSequenceKey.Namespace, eventToAppend.EventType, eventToAppend.Content, compliantEvent, subject);
            var contentHashes = migratedContent.ToDictionary(
                kvp => kvp.Key,
                kvp => eventHashCalculator.Calculate(eventToAppend.EventType.Id, eventToAppend.EventSourceId, kvp.Value));
            var eventHash = contentHashes.TryGetValue(eventToAppend.EventType.Generation, out var hash) ? hash : EventHash.NotSet;

            eventsToAppend.Add(new EventToAppendToStorage(
                nextSequenceNumber,
                eventToAppend.EventSourceType,
                eventToAppend.EventSourceId,
                eventToAppend.eventStreamType,
                eventToAppend.eventStreamId,
                eventToAppend.EventType,
                perEvent?[eventsToAppend.Count].CorrelationId ?? correlationId,
                CausationForStorage(WithBranchProvenance(eventToAppend.Causation ?? causation, watermark)),
                perEvent?[eventsToAppend.Count].CausedBy ?? causedByChain,
                eventToAppend.Tags,
                eventToAppend.Occurred ?? _timeProvider.GetUtcNow(),
                compliantEvent,
                eventHash,
                eventToAppend.Subject)
            {
                NamedTags = eventToAppend.NamedTags,
                EventSource = eventToAppend.EventSource ?? EventSourceName.NotSet,
                GenerationalContent = migratedContent,
                ContentHashes = contentHashes
            });

            nextSequenceNumber = nextSequenceNumber.Next();
        }

        return (eventsToAppend, constraintContexts);
    }

    async Task<Result<IEnumerable<AppendedEvent>, AppendManyResult>> AppendBatchToStorage(
        List<EventToAppendToStorage> eventsToAppend,
        CorrelationId correlationId,
        Occurrences.EffectReceipt? effectReceipt,
        ScheduledAppendBatch? schedules = null)
    {
        if (!await MayAppendAsync()) throw new ReservedEventSequenceName(_eventSequenceId);
        async Task<Result<IEnumerable<AppendedEvent>, DuplicateEventSequenceNumber>> AppendToStorage()
        {
            logger.AppendManyCallingStorage(_eventSequenceKey.EventStore, _eventSequenceKey.Namespace, _eventSequenceId, eventsToAppend.Count);
            if (schedules is not null)
            {
                return await AppendWithSchedulesToStorage(eventsToAppend, schedules);
            }

            return await AppendBatchWithNamespaceFence(
                eventsToAppend,
                () => eventsToAppend.Exists(@event => @event.NamedTags.Count > 0)
                    ? EventSequenceStorage.AppendManyWithNamedTags(eventsToAppend)
                    : EventSequenceStorage.AppendMany(eventsToAppend));
        }
        return effectReceipt is null
            ? await AppendWithRetries<IEnumerable<AppendedEvent>, AppendManyResult>(
                AppendToStorage,
                error => schedules?.Delivering.Count > 0 ? Task.CompletedTask : RenumberAppendMany(eventsToAppend, error),
                () => schedules?.Delivering.Count > 0
                    ? Task.FromResult<AppendManyResult?>(AppendManyResult.Failed(correlationId, [AppendError.SchedulesDelivering]))
                    : ValidateAppendManyRetry(correlationId),
                async () => await ReadBackAppend(eventsToAppend),
                async () =>
                {
                    // Schedules being delivered refuse the append without a collision, and a namespace fence reports an
                    // unknown commit as such, so its collisions are always with another append.
                    if (schedules?.Delivering.Count > 0 || _namespaceAppendStorage is not null) return (TakenSlotsOwner.AnotherAppend, null);
                    var (owner, stored) = await FindOwnerOfTakenSlots(eventsToAppend);
                    return (owner, stored);
                },
                () =>
                {
                    MarkAppendOutcomeUnknown(eventsToAppend[0].SequenceNumber);
                    return Task.FromResult(new AppendManyResult { CorrelationId = correlationId, Errors = [AppendError.AppendOutcomeUnknown] });
                },
                () => AppendManyResult.Failed(correlationId, [AppendError.SequenceNumberCollisionsPersisted]))
            : await AppendEffectToStorage(eventsToAppend, effectReceipt, correlationId);
    }

    async Task<(List<AppendedEvent> Events, AppendManyResult? Failure)> SettleAppendedBatch(
        List<AppendedEvent> appendedEventsList,
        List<EventToAppendToStorage> eventsToAppend,
        CorrelationId correlationId,
        Occurrences.EffectReceipt? effectReceipt)
    {
        if (appendedEventsList.Count == eventsToAppend.Count) return (appendedEventsList, null);

        // AppendEffectToStorage reads exactly one event per slot after reconciling its receipt range,
        // so an incomplete acknowledgment can only come from the ordinary storage append path.
#if DEBUG
        Debug.Assert(effectReceipt is null, "Effect receipt settlement returns every event in its durable range.");
#else
        if (effectReceipt is not null)
        {
            return (appendedEventsList, new AppendManyResult { CorrelationId = correlationId, Errors = [AppendError.EffectReceiptUnsettled] });
        }
#endif
        var readBack = await ReadBackAppend(eventsToAppend);
        if (readBack is null)
        {
            MarkAppendOutcomeUnknown(eventsToAppend[0].SequenceNumber);
            return (appendedEventsList, new AppendManyResult { CorrelationId = correlationId, Errors = [AppendError.AppendOutcomeUnknown] });
        }

        return (readBack, null);
    }

    async Task<Result<TAppended, TFailure>> AppendWithRetries<TAppended, TFailure>(
        Func<Task<Result<TAppended, DuplicateEventSequenceNumber>>> append,
        Func<DuplicateEventSequenceNumber, Task> renumber,
        Func<Task<TFailure?>> validateRetry,
        Func<Task<TAppended?>> settle,
        Func<Task<(TakenSlotsOwner Owner, TAppended? Stored)>> findOwner,
        Func<Task<TFailure>> unknown,
        Func<TFailure> collisionsPersisted)
        where TAppended : class
        where TFailure : class
    {
        var collisions = 0;
        while (true)
        {
            Result<TAppended, DuplicateEventSequenceNumber> result;
            try
            {
                result = await append();
            }
            catch (Exception error) when (CanSettleAppendFailure(error))
            {
                var stored = await settle();
                return stored is null ? await unknown() : Result<TAppended, TFailure>.Success(stored);
            }
            if (!result.TryGetError(out var duplicateError)) return Result<TAppended, TFailure>.Success(result.GetResult());

            // Decided before anything is renumbered or validated again: the events of this append must neither be stored
            // twice nor count as a concurrency violation against themselves.
            var (owner, own) = await findOwner();
            if (owner == TakenSlotsOwner.Unknown) return await unknown();
            if (owner == TakenSlotsOwner.ThisAppend) return Result<TAppended, TFailure>.Success(own!);
            await renumber(duplicateError);
            if (SequenceNumberCollisionsExhausted(++collisions)) return collisionsPersisted();
            if (await validateRetry() is { } failure) return failure;
        }
    }

    bool SequenceNumberCollisionsExhausted(int attempts)
    {
        if (attempts < MaxSequenceNumberCollisionAttempts) return false;
        logger.SequenceNumberCollisionsExhausted(_eventSequenceId, attempts);
        _metrics?.SequenceNumberCollisionsExhausted();
        return true;
    }

    Task RenumberAppendMany(List<EventToAppendToStorage> eventsToAppend, DuplicateEventSequenceNumber error)
    {
        HandleFailedAppendManyResult((Result<IEnumerable<AppendedEvent>, DuplicateEventSequenceNumber>)error, eventsToAppend);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Gets the causation as it is stored, honoring the configured property retention.
    /// </summary>
    /// <param name="causation">The causation chain.</param>
    /// <returns>The causation chain to store.</returns>
    /// <remarks>
    /// An import's own causation keeps its properties whatever the retention: they are what tells an interrupted
    /// commit which of its events are already in the log (decision 0023).
    /// </remarks>
    IEnumerable<Causation> CausationForStorage(IEnumerable<Causation> causation) =>
        options.Value.Events.CausationPropertyRetention == CausationPropertyRetention.Omit
            ? causation.Select(entry => entry.Type == CausationType.Import || Concepts.Branches.BranchProvenance.IsRetained(entry.Type) ? entry : entry with { Properties = new Dictionary<string, string>() }).ToArray()
            : causation;

    async Task<AppendResult> AppendValidAndCompliantEvent(
        EventSourceType eventSourceType,
        EventSourceId eventSourceId,
        EventStreamType eventStreamType,
        EventStreamId eventStreamId,
        EventType eventType,
        CorrelationId correlationId,
        IEnumerable<Causation> causation,
        Identity causedBy,
        IEnumerable<Tag> tags,
        ExpandoObject compliantEvent,
        JsonObject plaintextContent,
        ConstraintValidationContext constraintContext,
        DateTimeOffset? occurred,
        Subject? subject,
        IReadOnlyCollection<NamedTag> namedTags,
        EventSourceName? eventSource,
        EventPublication? publication,
        EventSequenceNumber? compensationFor = null)
    {
        if (!await MayAppendAsync()) throw new ReservedEventSequenceName(_eventSequenceId);
        causation = WithBranchProvenance(causation, await BranchWatermark());
        AppendedEvent committed;
        try
        {
            var identity = await IdentityStorage.GetFor(causedBy.WithoutDuplicates());

            // Transform plaintext, then protect every target generation under the original subject.
            var identifier = subject?.IsSet == true ? subject.Value : eventSourceId.Value;
            var migratedContent = await ProtectedMigrations.MigratePlaintext(_eventSequenceKey.EventStore, _eventSequenceKey.Namespace, eventType, plaintextContent, compliantEvent, identifier);

            // Calculate content hashes for each generation
            var contentHashes = migratedContent.ToDictionary(
                kvp => kvp.Key,
                kvp => eventHashCalculator.Calculate(eventType.Id, eventSourceId, kvp.Value));

            EventToAppendToStorage? attempted = null;
            async Task<Result<AppendedEvent, DuplicateEventSequenceNumber>> WriteToStorage()
            {
                var eventOccurred = attempted!.Occurred;
                logger.Appending(
                    _eventSequenceKey.EventStore,
                    _eventSequenceKey.Namespace,
                    _eventSequenceId,
                    eventType,
                    eventSourceId,
                    State.SequenceNumber);

                if (publication is not null)
                {
                    return await AppendPublicationToStorage(publication, new EventToAppendToStorage(
                        State.SequenceNumber,
                        eventSourceType,
                        eventSourceId,
                        eventStreamType,
                        eventStreamId,
                        eventType,
                        correlationId,
                        CausationForStorage(causation),
                        identity,
                        tags,
                        eventOccurred,
                        compliantEvent,
                        contentHashes[eventType.Generation],
                        subject)
                    {
                        NamedTags = namedTags,
                        EventSource = eventSource ?? EventSourceName.NotSet,
                        GenerationalContent = migratedContent,
                        ContentHashes = contentHashes
                    });
                }

                if (eventSource?.IsSet == true || compensationFor is not null)
                {
                    return await AppendThroughEventSource(
                        new EventToAppendToStorage(
                            State.SequenceNumber,
                            eventSourceType,
                            eventSourceId,
                            eventStreamType,
                            eventStreamId,
                            eventType,
                            correlationId,
                            CausationForStorage(causation),
                            identity,
                            tags,
                            eventOccurred,
                            compliantEvent,
                            contentHashes.TryGetValue(eventType.Generation, out var eventHash) ? eventHash : EventHash.NotSet,
                            subject)
                        {
                            NamedTags = namedTags,
                            EventSource = eventSource ?? EventSourceName.NotSet,
                            CompensationFor = compensationFor,
                            GenerationalContent = migratedContent,
                            ContentHashes = contentHashes
                        });
                }

                return namedTags.Count == 0
                    ? await EventSequenceStorage.Append(
                        State.SequenceNumber,
                        eventSourceType,
                        eventSourceId,
                        eventStreamType,
                        eventStreamId,
                        eventType,
                        correlationId,
                        CausationForStorage(causation),
                        identity,
                        tags,
                        eventOccurred,
                        migratedContent,
                        contentHashes,
                        subject)
                    : await EventSequenceStorage.Append(
                        State.SequenceNumber,
                        eventSourceType,
                        eventSourceId,
                        eventStreamType,
                        eventStreamId,
                        eventType,
                        correlationId,
                        CausationForStorage(causation),
                        identity,
                        tags,
                        eventOccurred,
                        migratedContent,
                        contentHashes,
                        subject,
                        namedTags);
            }
            Task<Result<AppendedEvent, DuplicateEventSequenceNumber>> AppendToStorage()
            {
                attempted = new EventToAppendToStorage(State.SequenceNumber, eventSourceType, eventSourceId, eventStreamType, eventStreamId, eventType, correlationId, CausationForStorage(causation), identity, tags, occurred ?? _timeProvider.GetUtcNow(), compliantEvent, contentHashes.TryGetValue(eventType.Generation, out var hash) ? hash : EventHash.NotSet, subject)
                {
                    CompensationFor = compensationFor,
                    Identity = publication,
                    GenerationalContent = migratedContent,
                    ContentHashes = contentHashes
                };
                return publication is null ? AppendSingleWithNamespaceFence(attempted, namedTags, eventSource, WriteToStorage) : WriteToStorage();
            }
            var appendResult = await AppendWithRetries(
                AppendToStorage,
                error => HandleFailedAppendResult((Result<AppendedEvent, DuplicateEventSequenceNumber>)error, eventType, eventSourceId, eventType.Id),
                () => ValidateAppendRetry(correlationId),
                async () => (await ReadBackAppend([attempted!]))?.Single(),
                async () =>
                {
                    // A publication settles its own replays by its identity.
                    if (publication is not null || _namespaceAppendStorage is not null) return (TakenSlotsOwner.AnotherAppend, null);
                    var (owner, stored) = await FindOwnerOfTakenSlots([attempted!]);
                    return (owner, owner == TakenSlotsOwner.ThisAppend ? stored[0] : null);
                },
                () =>
                {
                    MarkAppendOutcomeUnknown(attempted!.SequenceNumber);
                    return Task.FromResult(AppendResult.Failed(correlationId, [AppendError.AppendOutcomeUnknown]));
                },
                () => AppendResult.Failed(correlationId, [AppendError.SequenceNumberCollisionsPersisted]));
            if (appendResult.TryGetError(out var retryFailure)) return retryFailure;

            committed = appendResult.GetResult();
        }
        catch (Exception ex) when (_namespaceAppendStorage is null)
        {
            return HandleAppendEventException(ex, eventSourceType, eventSourceId, eventType, eventStreamId, correlationId);
        }

        var appendedSequenceNumber = committed.Context.SequenceNumber;
        if (State.SequenceNumber <= appendedSequenceNumber) State.SequenceNumber = appendedSequenceNumber.Next();
        await CompleteConfirmedAppend([committed], [(constraintContext, appendedSequenceNumber)]);
        return AppendResult.Success(correlationId, appendedSequenceNumber);
    }

    /// <summary>
    /// Appends a single event that is recorded against a registered event source.
    /// </summary>
    /// <param name="eventToAppend">The <see cref="EventToAppendToStorage"/> to append.</param>
    /// <returns>The appended event, or the duplicate sequence number error.</returns>
    /// <exception cref="ReservedEventSequenceName">The event sequence shares storage with a built-in event sequence.</exception>
    /// <remarks>
    /// The batch append is the storage operation that carries the event source, so a single event is appended as a batch of one.
    /// </remarks>
    async Task<Result<AppendedEvent, DuplicateEventSequenceNumber>> AppendThroughEventSource(EventToAppendToStorage eventToAppend)
    {
        if (!await MayAppendAsync()) throw new ReservedEventSequenceName(_eventSequenceId);
        var result = eventToAppend.NamedTags.Count > 0
            ? await EventSequenceStorage.AppendManyWithNamedTags([eventToAppend])
            : await EventSequenceStorage.AppendMany([eventToAppend]);
        return result.TryGetResult(out var appended)
            ? Result<AppendedEvent, DuplicateEventSequenceNumber>.Success(appended.Single())
            : result.GetError();
    }

    /// <summary>
    /// Hands durable events to live delivery, updates their constraint indexes, then snapshots the resulting watermark.
    /// </summary>
    /// <param name="appendedEvents">The <see cref="AppendedEvent">events</see> that are already durable in the log.</param>
    /// <param name="constraintUpdates">The <see cref="ConstraintValidationContext"/> of each appended event, paired with the <see cref="EventSequenceNumber"/> it got.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// No step here may fail the append, and no step may skip the ones after it. The events are durable and
    /// <see cref="EventSequenceState.SequenceNumber"/> has already advanced by the time this runs, so reporting a
    /// failure would make a retrying client append the same event a second time. The state snapshot is only a
    /// warm-start optimization - <see cref="EventSequencesStorageProvider"/> rebuilds the sequence number from the
    /// event tail on activation - so a failed write costs nothing but the head start. Losing the live dispatch is
    /// recovered by spilling the queues' subscribers to their catch-up path, the same recovery the queues apply
    /// under back-pressure, which re-reads the events from each observer's persisted cursor. The constraint indexes
    /// are updated regardless of how the earlier steps went, because a value that is durable in the log but missing
    /// from its unique index is invisible to validation and lets a later duplicate through.
    /// </remarks>
    async Task CompleteDurableAppend(
        List<AppendedEvent> appendedEvents,
        IEnumerable<(ConstraintValidationContext Context, EventSequenceNumber SequenceNumber)> constraintUpdates)
    {
        // An import commit is never delivered live: each committed chunk hands the observers it is meant for to
        // their catch-up path, which reads it and any interleaving appends in order (decision 0023). Neither call
        // holds the append; see EventSequence.LiveDispatch.cs.
        HandOverToLiveDelivery(appendedEvents, _committingImport);

        await UpdateConstraintIndexes(constraintUpdates);
        try
        {
            await PersistStateAfterAppends(appendedEvents.Count);
        }
        catch (Exception ex)
        {
            logger.FailedPersistingStateAfterAppends(_eventSequenceKey.EventStore, _eventSequenceKey.Namespace, _eventSequenceId, ex);
        }
    }

    async Task<Result<(ExpandoObject CompliantEvent, JsonObject CompliantContent, ConstraintValidationContext ConstraintValidationContext), AppendResult>> GetValidAndCompliantEvent(
        EventSourceType eventSourceType,
        EventSourceId eventSourceId,
        EventStreamType eventStreamType,
        EventStreamId eventStreamId,
        EventType eventType,
        JsonObject content,
        CorrelationId correlationId,
        Subject? subject = null,
        ConstraintBatchClaims? batchClaims = default,
        List<ProtectedValueUse>? keyUses = null)
    {
        var prepared = await PrepareCompliantEvent(eventSourceType, eventSourceId, eventStreamType, eventStreamId, eventType, content, correlationId, subject, batchClaims, keyUses);
        if (prepared.TryGetError(out var error))
        {
            return error;
        }

        return await ValidateConstraints(prepared.GetResult(), eventSourceType, eventSourceId, eventStreamId, eventType, correlationId);
    }

    /// <summary>
    /// Validates an event against its schema, makes it compliant and establishes its constraint context - everything
    /// short of validating the constraints.
    /// </summary>
    /// <param name="eventSourceType">The <see cref="EventSourceType"/>.</param>
    /// <param name="eventSourceId">The <see cref="EventSourceId"/>.</param>
    /// <param name="eventStreamType">The <see cref="EventStreamType"/>.</param>
    /// <param name="eventStreamId">The <see cref="EventStreamId"/>.</param>
    /// <param name="eventType">The <see cref="EventType"/>.</param>
    /// <param name="content">The content as given.</param>
    /// <param name="correlationId">The <see cref="CorrelationId"/>.</param>
    /// <param name="subject">The optional <see cref="Subject"/>.</param>
    /// <param name="batchClaims">The <see cref="ConstraintBatchClaims"/> of the batch, if any.</param>
    /// <param name="keyUses">Collects the protected value keys used, if requested.</param>
    /// <returns>The compliant event and its constraint context, or the failed <see cref="AppendResult"/>.</returns>
    /// <remarks>
    /// Kept apart from <see cref="ValidateConstraints"/> so a batch can prepare every event, read the constraint
    /// indexes for all of them at once, and only then validate each in order.
    /// </remarks>
    async Task<Result<(ExpandoObject CompliantEvent, JsonObject CompliantContent, ConstraintValidationContext ConstraintValidationContext), AppendResult>> PrepareCompliantEvent(
        EventSourceType eventSourceType,
        EventSourceId eventSourceId,
        EventStreamType eventStreamType,
        EventStreamId eventStreamId,
        EventType eventType,
        JsonObject content,
        CorrelationId correlationId,
        Subject? subject = null,
        ConstraintBatchClaims? batchClaims = default,
        List<ProtectedValueUse>? keyUses = null)
    {
        try
        {
            var eventSchema = await EventTypesStorage.GetFor(eventType.Id, eventType.Generation);
            if (EnforceEventTypeVisibility(eventType, eventSchema, correlationId) is { } visibilityViolation)
            {
                return visibilityViolation;
            }

            var schemaValidationResult = ValidateAgainstSchema(eventType, content, eventSchema, correlationId);
            if (schemaValidationResult.TryGetError(out var schemaError))
            {
                return schemaError;
            }

            var protectionSchema = await schemaCache.GetProtectionSchemaFor(_eventSequenceKey.EventStore, eventType.Id, eventType.Generation, eventSchema.Schema);
            var (compliantEventAsExpandoObject, compliantContent) = await MakeEventCompliant(eventSourceId, protectionSchema, content, subject, keyUses);

            // Constraint validation and index updates must operate on the ORIGINAL, pre-compliance content.
            // PII encryption is non-deterministic (a fresh data key and nonce per value), so hashing the
            // encrypted value would produce a different hash on every append — a [Unique] constraint on a
            // [PII] property would then never detect a collision and silently do nothing. Build a plaintext
            // expando from the original content for constraint purposes, while the encrypted expando is what
            // actually gets appended and persisted. When compliance left the content as it was - the same instance
            // comes back when the schema carries no metadata - the compliant expando already is the plaintext one.
            var plaintextEventAsExpandoObject = ReferenceEquals(compliantContent, content)
                ? compliantEventAsExpandoObject
                : expandoObjectConverter.ToExpandoObject(content, eventSchema.Schema);
            var personalData = new ConstraintPersonalDataOfEvent(
                subject?.IsSet == true ? subject : new Subject(eventSourceId.Value),
                ConstraintPersonalData.PropertiesOf(protectionSchema));
            var constraintContext = await EstablishConstraintContext(eventSourceId, eventType, correlationId, plaintextEventAsExpandoObject, eventSourceType, eventStreamType, eventStreamId, batchClaims, personalData);
            if (constraintContext.TryGetError(out var error))
            {
                return error;
            }

            return (compliantEventAsExpandoObject, compliantContent, constraintContext.GetResult());
        }
        catch (Exception ex)
        {
            var failed = HandleAppendEventException(ex, eventSourceType, eventSourceId, eventType, eventStreamId, correlationId);

            // Preparation writes no event, so an append that only met a silent key store can be retried unchanged.
            return IsTemporaryKeyFenceFailure(ex) ? AppendResult.Failed(correlationId, [AppendError.EncryptionKeyFenceUnavailable]) : failed;
        }
    }

    /// <summary>
    /// Validates the constraints of a prepared event.
    /// </summary>
    /// <param name="prepared">The prepared event, from <see cref="PrepareCompliantEvent"/>.</param>
    /// <param name="eventSourceType">The <see cref="EventSourceType"/>.</param>
    /// <param name="eventSourceId">The <see cref="EventSourceId"/>.</param>
    /// <param name="eventStreamId">The <see cref="EventStreamId"/>.</param>
    /// <param name="eventType">The <see cref="EventType"/>.</param>
    /// <param name="correlationId">The <see cref="CorrelationId"/>.</param>
    /// <returns>The prepared event when every constraint holds, or the failed <see cref="AppendResult"/>.</returns>
    async Task<Result<(ExpandoObject CompliantEvent, JsonObject CompliantContent, ConstraintValidationContext ConstraintValidationContext), AppendResult>> ValidateConstraints(
        (ExpandoObject CompliantEvent, JsonObject CompliantContent, ConstraintValidationContext ConstraintValidationContext) prepared,
        EventSourceType eventSourceType,
        EventSourceId eventSourceId,
        EventStreamId eventStreamId,
        EventType eventType,
        CorrelationId correlationId)
    {
        try
        {
            var constraintValidationResult = await prepared.ConstraintValidationContext.Validate();
            if (constraintValidationResult.IsValid)
            {
                return prepared;
            }

            _metrics?.ConstraintViolation(eventType.Id);
            return AppendResult.Failed(correlationId, constraintValidationResult.Violations);
        }
        catch (Exception ex)
        {
            return HandleAppendEventException(ex, eventSourceType, eventSourceId, eventType, eventStreamId, correlationId);
        }
    }

    AppendResult HandleAppendEventException(
        Exception ex,
        EventSourceType eventSourceType,
        EventSourceId eventSourceId,
        EventType eventType,
        EventStreamId eventStreamId,
        CorrelationId correlationId)
    {
        Activity.Current?.RecordFailure(ex);
        if (_constraintIndexPosition < State.SequenceNumber) MarkConstraintIndexGap(_constraintIndexPosition);
        _metrics?.FailedAppending(eventType.Id);
        logger.ErrorAppending(
            _eventSequenceKey.EventStore,
            _eventSequenceKey.Namespace,
            eventType,
            eventStreamId.Value,
            eventSourceType,
            eventSourceId,
            State.SequenceNumber,
            ex);

        return AppendResult.Failed(correlationId, [ex is EventPublicationConflict ? AppendError.EventPublicationConflict : ex.Message]);
    }

    async Task<(ExpandoObject ExpandoObject, JsonObject CompliantContent)> MakeEventCompliant(EventSourceId eventSourceId, JsonSchema schema, JsonObject content, Subject? subject = null, List<ProtectedValueUse>? keyUses = null)
    {
        var complianceIdentifier = subject?.IsSet == true ? subject.Value : eventSourceId.Value;
        JsonObject compliantEvent;
        if (keyUses is null)
        {
            compliantEvent = await jsonComplianceManagerProvider.Apply(_eventSequenceKey.EventStore, _eventSequenceKey.Namespace, schema, complianceIdentifier, content);
        }
        else
        {
            var reported = await jsonComplianceManagerProvider.ApplyReportingKeys(_eventSequenceKey.EventStore, _eventSequenceKey.Namespace, schema, complianceIdentifier, content);
            compliantEvent = reported.Value;
            keyUses.AddRange(reported.Uses);
        }

        var expandoObject = expandoObjectConverter.ToExpandoObject(compliantEvent, schema);
        return (expandoObject, compliantEvent);
    }

    async Task<Result<ConstraintValidationContext, AppendResult>> EstablishConstraintContext(
        EventSourceId eventSourceId,
        EventType eventType,
        CorrelationId correlationId,
        ExpandoObject compliantEventAsExpandoObject,
        EventSourceType? eventSourceType = default,
        EventStreamType? eventStreamType = default,
        EventStreamId? eventStreamId = default,
        ConstraintBatchClaims? batchClaims = default,
        ConstraintPersonalDataOfEvent? personalData = default)
    {
        if (_closedStreamsChanged)
        {
            _constraints = await constraintValidatorSetFactory.Create(_eventSequenceKey);
            _closedStreamsChanged = false;
        }

        if (IsGovernedByPendingIndex(eventType.Id))
        {
            _metrics?.ConstraintIndexRefused();
            return AppendResult.Failed(correlationId, [AppendError.ConstraintIndexUnavailable]);
        }

        return _constraints!.Establish(eventSourceId, eventType.Id, compliantEventAsExpandoObject, eventSourceType, eventStreamType, eventStreamId, batchClaims, personalData?.Subject, personalData?.Properties);
    }

    Result<bool, AppendResult> ValidateAgainstSchema(
        EventType eventType,
        JsonObject content,
        EventTypeSchema eventSchema,
        CorrelationId correlationId)
    {
        var validationErrors = eventSchema.Schema.Validate(content);
        if (validationErrors.Count == 0)
        {
            return true;
        }

        var violations = validationErrors.Select(error =>
        {
            var details = new ConstraintViolationDetails
            {
                ["path"] = error.Path ?? string.Empty,
                ["kind"] = error.Kind.ToString()
            };

            return new ConstraintViolation(
                eventType.Id,
                EventSequenceNumber.Unavailable,
                ConstraintType.Schema,
                new ConstraintName("SchemaValidation"),
                new ConstraintViolationMessage(error.ToString()),
                details);
        }).ToList();

        return AppendResult.Failed(correlationId, violations);
    }

    async Task HandleFailedAppendResult(
        Result<AppendedEvent, DuplicateEventSequenceNumber>? appendResult,
        EventType eventType,
        EventSourceId eventSourceId,
        string eventName)
    {
        if (appendResult is null)
        {
            return;
        }

        await appendResult.Match(
            evt => Task.CompletedTask,
            errorType => errorType switch
            {
                DuplicateEventSequenceNumber duplicateError => HandleAppendedDuplicateEvent(eventType, eventSourceId, eventName, duplicateError.NextAvailableSequenceNumber),
                _ => Task.FromException(new FailedAppendingEvent())
            });
    }

    Task HandleAppendedDuplicateEvent(EventType eventType, EventSourceId eventSourceId, string eventName, EventSequenceNumber nextAvailableSequenceNumber)
    {
        logger.DuplicateEvent(
            _eventSequenceKey.EventStore,
            _eventSequenceKey.Namespace,
            _eventSequenceId,
            eventType,
            eventSourceId,
            State.SequenceNumber);
        _metrics?.DuplicateEventSequenceNumber(eventName);
        if (nextAvailableSequenceNumber > State.SequenceNumber) MarkConstraintIndexGap(State.SequenceNumber);
        State.SequenceNumber = nextAvailableSequenceNumber;
        return Task.CompletedTask;
    }

    void HandleFailedAppendManyResult(
        Result<IEnumerable<AppendedEvent>, DuplicateEventSequenceNumber>? appendResult,
        List<EventToAppendToStorage> eventsToAppend)
    {
        if (appendResult is null)
        {
            return;
        }

        if (appendResult.TryGetError(out var duplicateError))
        {
            HandleAppendedDuplicateEventForMany(eventsToAppend, duplicateError.NextAvailableSequenceNumber);
        }
    }

    void HandleAppendedDuplicateEventForMany(List<EventToAppendToStorage> eventsToAppend, EventSequenceNumber nextAvailableSequenceNumber)
    {
        logger.DuplicateEventInMany(
            _eventSequenceKey.EventStore,
            _eventSequenceKey.Namespace,
            _eventSequenceId,
            nextAvailableSequenceNumber);

        foreach (var eventToAppend in eventsToAppend)
        {
            _metrics?.DuplicateEventSequenceNumber(eventToAppend.EventType.Id.Value);
        }

        // Re-number the whole batch from the next available sequence number so the resubmission no longer
        // collides with the numbers already in storage. Without this the same colliding numbers would be
        // resubmitted every retry and the single-threaded grain would wedge on DuplicateEventSequenceNumber.
        var sequenceNumber = nextAvailableSequenceNumber;
        for (var index = 0; index < eventsToAppend.Count; index++)
        {
            eventsToAppend[index] = eventsToAppend[index] with { SequenceNumber = sequenceNumber };
            sequenceNumber = sequenceNumber.Next();
        }
    }

    /// <summary>
    /// Persists the event sequence state as a warm-start snapshot on the first append after activation, and from then
    /// on once at least <see cref="Configuration.Events.StatePersistenceInterval"/> appends have accumulated since the
    /// last write, rather than on every append.
    /// </summary>
    /// <param name="appendedCount">Number of events appended by the current operation.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// The persisted state is only an optimization: <see cref="EventSequencesStorageProvider"/> rebuilds
    /// <see cref="EventSequenceState.SequenceNumber"/> from the actual event tail — and the per-event-type tails via
    /// aggregation — on every activation, so a crash between these periodic writes loses no sequence-number
    /// correctness. The next append still gets the right number.
    /// <para>
    /// The persisted state is also what records that the sequence exists: the event sequences of a namespace, and
    /// whether the namespace holds any data at all, are read from it - which is how the indexes a constraint change has
    /// made stale are found. Waiting for the interval would leave a sequence that has events, but fewer than the
    /// interval since it was activated, unlisted until it deactivates. So the first append after activation writes the
    /// state regardless; it is one write per activation, and it also records a sequence whose state was never persisted
    /// before. Should that write fail, the next append tries again.
    /// </para>
    /// </remarks>
    async Task PersistStateAfterAppends(int appendedCount)
    {
        _appendsSinceStateWrite += appendedCount;
        if (_stateWrittenSinceActivation && _appendsSinceStateWrite < _statePersistenceInterval)
        {
            return;
        }

        // Reset only once the write succeeded, so a failed write leaves the appends counted and deactivation still
        // flushes them even when no further append arrives.
        await WriteStateAsync();
        _appendsSinceStateWrite = 0;
        _stateWrittenSinceActivation = true;
    }

    async Task OnConstraintsChanged(ConstraintsChanged payload)
    {
        if (!await MayWriteAsync()) return;
        _constraints = await constraintValidatorSetFactory.Create(_eventSequenceKey);
    }

    Task OnConstraintsChangedError(Exception exception)
    {
        return Task.CompletedTask;
    }

    /// <summary>
    /// Re-reads the constraint validators when the constraints registered for the event store have changed since this
    /// grain last observed them.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// The <see cref="WellKnownBroadcastChannelNames.ConstraintsChanged"/> broadcast never reaches sequence grains
    /// (they are keyed differently to the constraints grain and are not implicit channel subscribers), so constraint
    /// changes are picked up here instead by a <see cref="ConstraintsVersion"/> check. The version is a
    /// content-derived stamp, so it is stable across constraints-grain deactivation and consistent across silos —
    /// the validators are only re-read when the constraints genuinely changed.
    /// <para>
    /// Rebuilding a stale index is not started from here. A grain only sees a change while it is active and still
    /// holds the definitions it had before, so an inactive sequence would never be reindexed. The constraints grain
    /// starts the rebuild for every event sequence when the definitions are registered, see <see cref="IConstraintIndexes"/>,
    /// and calls <see cref="RefreshConstraints"/> on each sequence it reindexes first, so the throttle never leaves a
    /// sequence appending unindexed values while its index is being rebuilt.
    /// </para>
    /// <para>
    /// The check is throttled to <see cref="Configuration.Events.ConstraintsVersionCheckInterval"/> rather than run
    /// on every append. Reading the version is cheap inside the constraints grain, but reaching it is not: there is
    /// one activation per event store, single-threaded, so an unthrottled check would serialize every append in the
    /// event store behind that one grain's turn — across every sequence, namespace and silo — and pay a cross-silo
    /// call for each sequence not co-located with it. Throttling bounds how long an already-active sequence can miss
    /// a newly registered constraint; it does not affect a sequence activating afterwards, which reads the
    /// constraints outright.
    /// </para>
    /// </remarks>
    async Task RefreshConstraintsIfChanged()
    {
        if (!IsConstraintsVersionCheckDue())
        {
            return;
        }

        var version = await ConstraintsGrain.GetVersion();
        if (version == _constraintsVersion)
        {
            return;
        }

        _constraints = await constraintValidatorSetFactory.Create(_eventSequenceKey);
        _constraintsVersion = version;
    }

    /// <summary>
    /// Decides whether enough time has passed to check the constraints version again.
    /// </summary>
    /// <returns>True when the check is due, false when the last one is still within the interval.</returns>
    /// <remarks>
    /// The timestamp is advanced when the check is found due rather than after it completes, so a slow or failing
    /// constraints grain cannot make every subsequent append re-attempt the call. No synchronization is needed: the
    /// grain is non-reentrant, so only one turn is ever inside this.
    /// <para>
    /// It starts unset, so the first append after an activation always checks. Everything the throttle is there to
    /// avoid - a call per append, serialized behind the one constraints activation in the event store - is still
    /// avoided; this costs one extra read per activation.
    /// </para>
    /// </remarks>
    bool IsConstraintsVersionCheckDue()
    {
        if (_constraintsVersionCheckInterval <= TimeSpan.Zero || _lastConstraintsVersionCheck == 0)
        {
            _lastConstraintsVersionCheck = Stopwatch.GetTimestamp();
            return true;
        }

        var now = Stopwatch.GetTimestamp();
        if (Stopwatch.GetElapsedTime(_lastConstraintsVersionCheck, now) < _constraintsVersionCheckInterval)
        {
            return false;
        }

        _lastConstraintsVersionCheck = now;
        return true;
    }
}
