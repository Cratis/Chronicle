// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Grpc;
using Cratis.Monads;
using Orleans.CodeGeneration;
using Orleans.Concurrency;

namespace Cratis.Chronicle.EventSequences;

/// <summary>
/// Defines the event sequence.
/// </summary>
[KeyedBy<EventSequenceKey>]
[BelongsTo(WellKnownServices.EventSequenceQueries)]
[Version(10)]
public partial interface IEventSequence : IGrainWithStringKey
{
    /// <summary>
    /// Reconciles the projection, capture and pattern-capture subscriptions of the namespace of the event log.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// Run by the log when it activates and by the <see cref="Supervision.ISiloSupervisor"/> of the silo after a silo has left
    /// the cluster. It does nothing on a sequence other than the event log. Interleaved because subscribing an observer
    /// reads the tail of this sequence.
    /// </remarks>
    [AlwaysInterleave]
    Task ReconcileSubscriptions();

    /// <summary>
    /// Appends a compensating event for an event that is already in the event sequence.
    /// </summary>
    /// <param name="compensationFor">The <see cref="EventSequenceNumber"/> of the event being compensated for.</param>
    /// <param name="eventType">The <see cref="EventType"/> of the compensating event. It must be declared as a compensation for the type of the event being compensated.</param>
    /// <param name="content">The JSON payload of the compensating event.</param>
    /// <param name="correlationId">The <see cref="CorrelationId"/> for the event.</param>
    /// <param name="causation">Collection of <see cref="Causation"/> for the event.</param>
    /// <param name="causedBy">The <see cref="Identity"/> of the entity that caused the event.</param>
    /// <param name="tags">Collection of <see cref="Tag"/> for the event.</param>
    /// <param name="occurred">Optional occurred time. If null, the server will set it to approximately the time of append.</param>
    /// <returns>An <see cref="AppendResult"/> indicating the result of the operation.</returns>
    /// <remarks>
    /// The compensating event is appended to the same event source and stream as the original and records the
    /// original's sequence number. The original event is never changed.
    /// </remarks>
    Task<AppendResult> Compensate(
        EventSequenceNumber compensationFor,
        EventType eventType,
        JsonObject content,
        CorrelationId correlationId,
        IEnumerable<Causation> causation,
        Identity causedBy,
        IEnumerable<Tag> tags,
        DateTimeOffset? occurred = null);

    /// <summary>
    /// Rehydrate the event sequence.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    Task Rehydrate();

    /// <summary>
    /// Wait for preceding append calls to finish executing on this sequence.
    /// </summary>
    /// <returns>Awaitable task. Failure or timeout does not confirm that preceding appends have finished.</returns>
    /// <remarks>
    /// This call must not interleave with appends. A caller's response timeout does not cancel an executing append;
    /// awaiting this barrier before reading storage prevents acknowledging history while that append can still commit.
    /// This is an execution barrier, not a reservation against future appends or a storage transaction fence.
    /// </remarks>
    Task DrainAppends();

    /// <summary>
    /// Copy the events production appended since the last copy into the event log of a rehearsal.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// Production's event log calls this on the event logs of its open rehearsals after it appended, without waiting. It
    /// does nothing on any other event sequence, or on a rehearsal that has no event of its own yet.
    /// </remarks>
    [OneWay]
    Task MirrorOrigin();

    /// <summary>
    /// Change the copies a rehearsal holds of production's events of an event source the way production redacted or
    /// revised them, and replay the read models of the rehearsal and its branches that observe them.
    /// </summary>
    /// <param name="eventSourceId">The <see cref="EventSourceId"/> of the events production changed.</param>
    /// <param name="eventTypes">The types the events had before they were changed.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// Production's event log calls this on the event logs of its open rehearsals after it redacted or revised events,
    /// without waiting. It does nothing on any other event sequence.
    /// </remarks>
    [OneWay]
    Task MirrorOriginChanges(EventSourceId eventSourceId, IEnumerable<EventType> eventTypes);

    /// <summary>
    /// Re-read the constraints registered for the event store and rebuild the validators from them.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// Called before a reindex of this sequence starts, so that the sequence maintains the index of a newly covered
    /// constraint for every append from this moment on - and every append before it is covered by the reindex, which
    /// reads the sequence's events. It is deliberately not interleaved: an append in progress completes, including its
    /// index update, before the validators are replaced.
    /// </remarks>
    Task RefreshConstraints();

    /// <summary>
    /// Suspend repair writes for constraints being rebuilt by a job.
    /// </summary>
    /// <param name="runId">The job step identity, attempt, start time and owning job; earlier kernels omit the owning job.</param>
    /// <param name="names">The constraints being rebuilt.</param>
    /// <returns>Awaitable task.</returns>
    Task ConstraintIndexRebuildStarting(ConstraintIndexRebuildRunId runId, IEnumerable<ConstraintName> names);

    /// <summary>
    /// Restore index updates beyond a rebuild's confirmed progress.
    /// </summary>
    /// <param name="runId">The job step identity, attempt, start time and owning job; earlier kernels omit the owning job.</param>
    /// <param name="names">The rebuilt constraints.</param>
    /// <param name="outcome">The job's confirmed write progress.</param>
    /// <returns>Awaitable task.</returns>
    Task ConstraintIndexRebuilt(ConstraintIndexRebuildRunId runId, IEnumerable<ConstraintName> names, ConstraintIndexRebuildOutcome outcome);

    /// <summary>
    /// Get the next sequence number.
    /// </summary>
    /// <returns>Next sequence number.</returns>
    /// <remarks>
    /// Served concurrently with an in-flight append rather than queued behind it. The sequence number is only advanced
    /// after the append is durable, so the value returned during an append is the one from before it commits.
    /// </remarks>
    [AlwaysInterleave]
    Task<EventSequenceNumber> GetNextSequenceNumber();

    /// <summary>
    /// Get the sequence number of the last (tail) event in the sequence.
    /// </summary>
    /// <returns>Tail sequence number.</returns>
    /// <remarks>
    /// Served concurrently with an in-flight append rather than queued behind it. The sequence number is only advanced
    /// after the append is durable, so the value returned during an append is the one from before it commits.
    /// </remarks>
    [AlwaysInterleave]
    Task<EventSequenceNumber> GetTailSequenceNumber();

    /// <summary>
    /// Get the sequence number of the tail event in the sequence filtered by event types.
    /// </summary>
    /// <param name="eventTypes">Event types to filter on.</param>
    /// <returns>Tail sequence number.</returns>
    /// <remarks>
    /// The method will filter down on the event types and give you the highest sequence number for the given event types.
    /// </remarks>
    [AlwaysInterleave]
    Task<EventSequenceNumber> GetTailSequenceNumberForEventTypes(IEnumerable<EventType> eventTypes);

    /// <summary>
    /// Get the next sequence number greater or equal to a specific sequence number with optionally filtered on event types and event source id.
    /// </summary>
    /// <param name="sequenceNumber">The sequence number to search from.</param>
    /// <param name="eventTypes">Optional event types to get for.</param>
    /// <param name="eventSourceId">Optional <see cref="EventSourceId"/> to get for. It won't filter by this if omitted.</param>
    /// <returns>
    /// <p>The last sequence number.</p>
    /// <p>If providing event types, this will give the last sequence number from the selection of event types.</p>
    /// <p>If no event is found, it will return <see cref="EventSequenceNumber.Unavailable"/>.</p>
    /// </returns>
    [AlwaysInterleave]
    Task<Result<EventSequenceNumber, GetSequenceNumberError>> GetNextSequenceNumberGreaterOrEqualTo(
        EventSequenceNumber sequenceNumber,
        IEnumerable<EventType>? eventTypes = null,
        EventSourceId? eventSourceId = null);

    /// <summary>
    /// Publishes one immutable durable intent through normal validation, compliance and event migration.
    /// </summary>
    /// <param name="publicationId">The opaque deterministic identity persisted with the intent, scoped to this destination.</param>
    /// <param name="intentFingerprint">The persisted digest of the plaintext intent and all append context.</param>
    /// <param name="event">The event from the durable intent.</param>
    /// <param name="correlationId">The original correlation identity.</param>
    /// <param name="causation">The original causation chain.</param>
    /// <param name="causedBy">The original identity chain.</param>
    /// <returns>The existing or newly committed sequence number, or an explicit append failure.</returns>
    /// <remarks>
    /// Kernel-owned publication only; this does not expose a client registration or gRPC API.
    /// A retry must reuse the same persisted intent. Replay must allocate a new occurrence identity.
    /// </remarks>
    Task<AppendResult> AppendPublication(string publicationId, string intentFingerprint, EventToAppend @event, CorrelationId correlationId, IEnumerable<Causation> causation, Identity causedBy);

    /// <summary>
    /// Looks up an occurrence effect before validation and commits its events and receipt atomically.
    /// </summary>
    /// <param name="events">The events; empty for a protected validate-only decision.</param>
    /// <param name="correlationId">The correlation identifier.</param>
    /// <param name="causation">The causation chain.</param>
    /// <param name="causedBy">The identity that caused the append.</param>
    /// <param name="concurrencyScopes">The protected decision scopes.</param>
    /// <param name="effectReceipt">The occurrence effect and optional response.</param>
    /// <returns>The append result or the winning receipt.</returns>
    Task<AppendManyResult> AppendManyWithEffectReceipt(IEnumerable<EventToAppend> events, CorrelationId correlationId, IEnumerable<Causation> causation, Identity causedBy, ConcurrencyScopes concurrencyScopes, Occurrences.EffectReceipt effectReceipt);

    /// <summary>
    /// Appends events and schedules appends in one commit: the events and the schedules exist together or not at all.
    /// </summary>
    /// <param name="events">The events to append.</param>
    /// <param name="correlationId">The correlation identifier.</param>
    /// <param name="causation">The causation chain.</param>
    /// <param name="causedBy">The identity the events are appended as, and the schedules are delivered as.</param>
    /// <param name="concurrencyScopes">The concurrency scopes of the events.</param>
    /// <param name="schedules">The scheduled appends, each as a schedule made on its own would: a pending key is replaced, identical content is a no-op.</param>
    /// <returns>The append result, with the outcome of each schedule.</returns>
    /// <remarks>
    /// A refused event, a refused schedule or a schedule whose key is being delivered refuses the whole append, and nothing is written.
    /// </remarks>
    Task<AppendManyResult> AppendManyWithSchedules(IEnumerable<EventToAppend> events, CorrelationId correlationId, IEnumerable<Causation> causation, Identity causedBy, ConcurrencyScopes concurrencyScopes, IEnumerable<ScheduledAppends.ScheduledAppendRequest> schedules);

    /// <summary>
    /// Atomically validates every guard and appends the batch using the conjunction-aware cluster protocol.
    /// </summary>
    /// <param name="events">The events.</param>
    /// <param name="correlationId">The correlation identifier.</param>
    /// <param name="causation">The causation chain.</param>
    /// <param name="causedBy">The identity.</param>
    /// <param name="concurrencyScopes">The ordered guards.</param>
    /// <returns>The append result.</returns>
    Task<AppendManyResult> AppendManyWithConjunctions(IEnumerable<EventToAppend> events, CorrelationId correlationId, IEnumerable<Causation> causation, Identity causedBy, ConcurrencyScopeConjunctions concurrencyScopes);

    /// <summary>
    /// Appends a guarded occurrence effect using the conjunction-aware cluster protocol.
    /// </summary>
    /// <param name="events">The events.</param>
    /// <param name="correlationId">The correlation identifier.</param>
    /// <param name="causation">The causation chain.</param>
    /// <param name="causedBy">The identity.</param>
    /// <param name="concurrencyScopes">The ordered guards.</param>
    /// <param name="effectReceipt">The receipt to commit atomically.</param>
    /// <returns>The append result.</returns>
    Task<AppendManyResult> AppendManyWithConjunctionsAndEffectReceipt(IEnumerable<EventToAppend> events, CorrelationId correlationId, IEnumerable<Causation> causation, Identity causedBy, ConcurrencyScopeConjunctions concurrencyScopes, Occurrences.EffectReceipt effectReceipt);

    /// <summary>
    /// Records an unprotected NoEvents or Refused outcome, first writer wins.
    /// </summary>
    /// <param name="effectReceipt">The occurrence effect and optional response.</param>
    /// <param name="outcome">The NoEvents or Refused outcome.</param>
    /// <param name="reasons">The refusal reasons.</param>
    /// <returns>The winning receipt and whether this call recorded it.</returns>
    Task<Occurrences.RecordEffectReceiptResult> RecordEffectReceipt(Occurrences.EffectReceipt effectReceipt, Storage.Occurrences.EffectOutcome outcome, IReadOnlyList<string> reasons);

    /// <summary>
    /// Appends an event to the event sequence.
    /// </summary>
    /// <param name="eventSourceId">The <see cref="EventSourceId"/> of the event source.</param>
    /// <param name="event">The event to append.</param>
    /// <param name="correlationId">The <see cref="CorrelationId"/> for the event.</param>
    /// <param name="causation">Collection of <see cref="Causation"/> for the event.</param>
    /// <param name="causedBy">The <see cref="Identity"/> of the entity that caused the event.</param>
    /// <param name="tags">Collection of <see cref="Tag"/> for the event.</param>
    /// <param name="eventSourceType">Optional <see cref="EventSourceType"/> to specify the type of the event source. Defaults to <see cref="EventSourceType.Default"/>.</param>
    /// <param name="eventStreamType">Optional <see cref="EventStreamType"/> to specify the type of the event stream. Defaults to <see cref="EventStreamType.All"/>.</param>
    /// <param name="eventStreamId">Optional <see cref="EventStreamId"/> to specify the identifier of the event stream. Defaults to <see cref="EventStreamId.Default"/>.</param>
    /// <returns>An <see cref="AppendResult"/> indicating the result of the append operation.</returns>
    Task<AppendResult> Append(
        EventSourceId eventSourceId,
        object @event,
        CorrelationId? correlationId = default,
        IEnumerable<Causation>? causation = default,
        Identity? causedBy = default,
        IEnumerable<Tag>? tags = default,
        EventSourceType? eventSourceType = default,
        EventStreamType? eventStreamType = default,
        EventStreamId? eventStreamId = default);

    /// <summary>
    /// Append a single event to the event store.
    /// </summary>
    /// <param name="eventSourceType">The <see cref="EventSourceType"/> to append for.</param>
    /// <param name="eventSourceId">The <see cref="EventSourceId"/> to append for.</param>
    /// <param name="eventStreamType">the <see cref="EventStreamType"/> to append to.</param>
    /// <param name="eventStreamId">The <see cref="EventStreamId"/> to append to.</param>
    /// <param name="eventType">The <see cref="EventType">type of event</see> to append.</param>
    /// <param name="content">The JSON payload of the event.</param>
    /// <param name="correlationId">The <see cref="CorrelationId"/> for the event.</param>
    /// <param name="causation">Collection of <see cref="Causation"/>.</param>
    /// <param name="causedBy">The person, system or service that caused the event, defined by <see cref="Identity"/>.</param>
    /// <param name="tags">Collection of <see cref="Tag"/> for the event.</param>
    /// <param name="concurrencyScope">The <see cref="ConcurrencyScope"/>.</param>
    /// <param name="occurred">Optional occurred time. If null, the server will set it to approximately the time of append.</param>
    /// <param name="subject">Optional <see cref="Subject"/> identifying the target the event is about. Used as the identity for compliance concerns such as PII encryption keys. When omitted, the <paramref name="eventSourceId"/> is used as the subject.</param>
    /// <returns>Awaitable <see cref="Task"/>.</returns>
    Task<AppendResult> Append(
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
        Subject? subject = null);

    /// <summary>
    /// Appends an event carrying structured named tags.
    /// </summary>
    /// <param name="eventSourceType">The event source type.</param>
    /// <param name="eventSourceId">The event source id.</param>
    /// <param name="eventStreamType">The stream type.</param>
    /// <param name="eventStreamId">The stream id.</param>
    /// <param name="eventType">The event type.</param>
    /// <param name="content">The event content.</param>
    /// <param name="correlationId">The correlation id.</param>
    /// <param name="causation">The causation chain.</param>
    /// <param name="causedBy">The identity.</param>
    /// <param name="tags">The legacy tags.</param>
    /// <param name="concurrencyScope">The concurrency scope.</param>
    /// <param name="occurred">The occurrence time.</param>
    /// <param name="subject">The subject.</param>
    /// <param name="namedTags">The named tags.</param>
    /// <param name="eventSource">Optional name of the registered event source definition the event is appended through.</param>
    /// <returns>The append result.</returns>
    Task<AppendResult> Append(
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
        EventSourceName? eventSource = null);

    /// <summary>
    /// Append a single event to the event store.
    /// </summary>
    /// <param name="events">Collection of <see cref="EventToAppend">events</see> to append.</param>
    /// <param name="correlationId">The <see cref="CorrelationId"/> for the event.</param>
    /// <param name="causation">Collection of <see cref="Causation"/>.</param>
    /// <param name="causedBy">The person, system or service that caused the events, defined by <see cref="Identity"/>.</param>
    /// <param name="concurrencyScopes">The <see cref="ConcurrencyScopes"/>.</param>
    /// <returns>Awaitable <see cref="Task"/>.</returns>
    Task<AppendManyResult> AppendMany(
        IEnumerable<EventToAppend> events,
        CorrelationId correlationId,
        IEnumerable<Causation> causation,
        Identity causedBy,
        ConcurrencyScopes concurrencyScopes);

    /// <summary>
    /// Appends an event once for a durable idempotency key.
    /// </summary>
    /// <param name="event">The event to append.</param>
    /// <param name="idempotencyKey">The key identifying the append intent.</param>
    /// <param name="correlationId">The attempt's correlation identifier.</param>
    /// <param name="causation">The causation chain.</param>
    /// <param name="causedBy">The identity causing the append.</param>
    /// <param name="concurrencyScope">The concurrency scope, checked only for a new append.</param>
    /// <returns>The append settlement.</returns>
    Task<IdempotentAppendResult> AppendWithIdempotencyKey(EventToAppend @event, IdempotencyKey idempotencyKey, CorrelationId correlationId, IEnumerable<Causation> causation, Identity causedBy, ConcurrencyScope concurrencyScope);

    /// <summary>
    /// Appends an event forwarded by an event store subscription once for a key the kernel derived.
    /// </summary>
    /// <param name="event">The event to append.</param>
    /// <param name="idempotencyKey">The key the kernel derived from the source event. It is kept apart from keys callers supply.</param>
    /// <param name="correlationId">The attempt's correlation identifier.</param>
    /// <param name="causation">The causation chain.</param>
    /// <param name="causedBy">The identity causing the append.</param>
    /// <param name="concurrencyScope">The concurrency scope, checked only for a new append.</param>
    /// <returns>The append settlement.</returns>
    Task<IdempotentAppendResult> AppendForwardedFromSubscription(EventToAppend @event, IdempotencyKey idempotencyKey, CorrelationId correlationId, IEnumerable<Causation> causation, Identity causedBy, ConcurrencyScope concurrencyScope);

    /// <summary>
    /// Appends events forwarded by an event store subscription as one idempotent batch. The receiving sequence marks every key as a
    /// kernel forward, so the keys settle in the same domain as <see cref="AppendForwardedFromSubscription"/> whatever the caller sent.
    /// </summary>
    /// <param name="events">The events to append.</param>
    /// <param name="idempotencyKeys">The kernel-derived keys, one per event and in the same order.</param>
    /// <param name="correlationId">The attempt's correlation identifier.</param>
    /// <param name="causation">The causation chain.</param>
    /// <param name="causedBy">The identity causing the append.</param>
    /// <returns>The batch settlement.</returns>
    Task<IdempotentAppendManyResult> AppendForwardedBatchFromSubscription(IEnumerable<EventToAppend> events, IReadOnlyList<IdempotencyKey> idempotencyKeys, CorrelationId correlationId, IEnumerable<Causation> causation, Identity causedBy);

    /// <summary>
    /// Append a batch, settling keyed events against their durable identities and always appending unkeyed events.
    /// </summary>
    /// <param name="events">The requested events, in order.</param>
    /// <param name="idempotencyKeys">One optional key per event, in the same order.</param>
    /// <param name="correlationId">The attempt's correlation identifier.</param>
    /// <param name="causation">The causation chain.</param>
    /// <param name="causedBy">The identity causing the append.</param>
    /// <param name="concurrencyScopes">
    /// Checked while any event remains to be written: as given for sources with events still to write and for sources the batch only reads,
    /// and from their highest durable event onward for sources whose events are all already durable. A fully settled replay checks nothing.
    /// </param>
    /// <returns>The batch settlement, with sequence numbers and outcomes in request order on success.</returns>
    Task<IdempotentAppendManyResult> AppendManyWithIdempotencyKeys(IEnumerable<EventToAppend> events, IReadOnlyList<IdempotencyKey?> idempotencyKeys, CorrelationId correlationId, IEnumerable<Causation> causation, Identity causedBy, ConcurrencyScopes concurrencyScopes);

    /// <summary>
    /// Revise a specific event in the event store.
    /// </summary>
    /// <param name="sequenceNumber">The <see cref="EventSequenceNumber"/> of the event to revise.</param>
    /// <param name="eventType">The <see cref="EventType">type of event</see> to revise.</param>
    /// <param name="content">The JSON payload of the event.</param>
    /// <param name="correlationId">The <see cref="CorrelationId"/> for the event.</param>
    /// <param name="causation">Collection of <see cref="Causation"/>.</param>
    /// <param name="causedBy">The person, system or service that caused the revision, defined by <see cref="Identity"/>.</param>
    /// <returns>Awaitable <see cref="Task"/>.</returns>
    /// <remarks>
    /// The type of the event has to be the same as the original event at the sequence number.
    /// Its generational information is taken into account when revising.
    /// </remarks>
    Task Revise(
        EventSequenceNumber sequenceNumber,
        EventType eventType,
        JsonObject content,
        CorrelationId correlationId,
        IEnumerable<Causation> causation,
        Identity causedBy);

    /// <summary>
    /// Redact an event at a specific sequence number.
    /// </summary>
    /// <param name="sequenceNumber"><see cref="EventSequenceNumber"/> to redact.</param>
    /// <param name="reason">Reason for redacting.</param>
    /// <param name="correlationId">The <see cref="CorrelationId"/> for the event.</param>
    /// <param name="causation">Collection of <see cref="Causation"/>.</param>
    /// <param name="causedBy">The person, system or service that caused the redaction, defined by <see cref="Identity"/>.</param>
    /// <returns>Awaitable task.</returns>
    Task Redact(
        EventSequenceNumber sequenceNumber,
        RedactionReason reason,
        CorrelationId correlationId,
        IEnumerable<Causation> causation,
        Identity causedBy);

    /// <summary>
    /// Redact all events for a specific <see cref="EventSourceId"/>.
    /// </summary>
    /// <param name="eventSourceId"><see cref="EventSourceId"/> to redact.</param>
    /// <param name="reason">Reason for redacting.</param>
    /// <param name="eventTypes">Optionally any specific event types.</param>
    /// <param name="correlationId">The <see cref="CorrelationId"/> for the event.</param>
    /// <param name="causation">Collection of <see cref="Causation"/>.</param>
    /// <param name="causedBy">The person, system or service that caused the redaction, defined by <see cref="Identity"/>.</param>
    /// <returns>Awaitable task.</returns>
    Task Redact(
        EventSourceId eventSourceId,
        RedactionReason reason,
        IEnumerable<EventType> eventTypes,
        CorrelationId correlationId,
        IEnumerable<Causation> causation,
        Identity causedBy);

    /// <summary>
    /// Complete a stream so that no further events can be appended to it.
    /// </summary>
    /// <param name="eventStreamType">The <see cref="EventStreamType"/> identifying the stream's type.</param>
    /// <param name="eventStreamId">The <see cref="EventStreamId"/> identifying the stream within the type.</param>
    /// <returns>A <see cref="Result{TSuccess, TError}"/> containing the tail <see cref="EventSequenceNumber"/> at the moment of completion on success, or a <see cref="CompleteStreamError"/> describing why the operation was rejected.</returns>
    /// <remarks>
    /// The default stream — <see cref="EventStreamType.All"/> paired with the default <see cref="EventStreamId"/> — can never be completed and will return
    /// <see cref="CompleteStreamError.DefaultStreamCannotBeCompleted"/>. Completing an already-completed stream returns
    /// <see cref="CompleteStreamError.AlreadyCompleted"/> and leaves the stream in its completed state.
    /// </remarks>
    Task<Result<EventSequenceNumber, CompleteStreamError>> CompleteStream(EventStreamType eventStreamType, EventStreamId eventStreamId);

    /// <summary>
    /// Manually close a nonempty scope in the same grain turn as its optional tail check.
    /// </summary>
    /// <param name="scope">The scope to close.</param>
    /// <param name="expectedTailSequenceNumber">An optional expected scope tail.</param>
    /// <returns>The sequence tail at closure, or a completion error.</returns>
    /// <remarks>
    /// A covering manual closure returns AlreadyCompleted without writing. Coverage only by event-owned
    /// closures still writes a manual closure, so a later reopening event cannot undo the manual decision.
    /// </remarks>
    Task<Result<EventSequenceNumber, CompleteStreamError>> CompleteStream(ClosedStreamScope scope, EventSequenceNumber? expectedTailSequenceNumber = default);

    /// <summary>
    /// Check whether a scope is covered by any persisted closure.
    /// </summary>
    /// <param name="scope">The scope to check.</param>
    /// <returns>True if covered.</returns>
    Task<bool> IsStreamCompleted(ClosedStreamScope scope);

    /// <summary>
    /// Repairs an exact manual closure after durably auditing the operator's decision.
    /// </summary>
    /// <param name="scope">The exact scope to reopen.</param>
    /// <param name="reason">The repair reason.</param>
    /// <param name="correlationId">The correlation identifier.</param>
    /// <param name="causation">The causation chain.</param>
    /// <param name="causedBy">The authenticated operator.</param>
    /// <returns>Success or the reason the repair was rejected.</returns>
    Task<Result<Sequences.ReopenStreamScopeError>> ReopenCompletedStream(ClosedStreamScope scope, string reason, CorrelationId correlationId, IEnumerable<Causation> causation, Identity causedBy);

    /// <summary>
    /// Check whether or not the supplied stream has been completed.
    /// </summary>
    /// <param name="eventStreamType">The <see cref="EventStreamType"/> identifying the stream's type.</param>
    /// <param name="eventStreamId">The <see cref="EventStreamId"/> identifying the stream within the type.</param>
    /// <returns>True if the stream has been completed; false otherwise.</returns>
    [Query]
    Task<bool> IsStreamCompleted(EventStreamType eventStreamType, EventStreamId eventStreamId);

    /// <summary>
    /// Validates one chunk of an import against the constraints, in staging order, together with the claims of the
    /// chunks validated before it in the same import.
    /// </summary>
    /// <param name="importId">The <see cref="Concepts.Imports.ImportId"/> whose claims accumulate.</param>
    /// <param name="first">True for the first chunk, which starts the import's claims over.</param>
    /// <param name="events">The staged events of the chunk.</param>
    /// <returns>The <see cref="Imports.ImportChunkValidationResult"/>; nothing is written and no key is created. A first chunk is told to wait, and nothing is validated, while the sequence already keeps claims for as many imports as it bounds them to.</returns>
    Task<Imports.ImportChunkValidationResult> ValidateImportChunk(Concepts.Imports.ImportId importId, bool first, IReadOnlyList<Imports.ImportEventToAppend> events);

    /// <summary>
    /// Forgets the claims an import's validation accumulated.
    /// </summary>
    /// <param name="importId">The <see cref="Concepts.Imports.ImportId"/>.</param>
    /// <returns>Awaitable task.</returns>
    Task EndImportValidation(Concepts.Imports.ImportId importId);

    /// <summary>
    /// Commits one chunk of an import: each event is validated again and settled on its own, and the chunk is stored in
    /// one transaction without being delivered live. Every subscribed observer the chunk is meant for is then handed to
    /// its catch-up path, as the appended-events queue hands over a lagging observer.
    /// </summary>
    /// <param name="importId">The <see cref="Concepts.Imports.ImportId"/>.</param>
    /// <param name="chunkIndex">The index of the chunk being committed.</param>
    /// <param name="committedFrom">The sequence number from which the log may already hold these events from an interrupted commit: past the events the commit already recorded, so a search never reads what earlier chunks or slices were given.</param>
    /// <param name="mayBeCommitted">True when an earlier attempt may have stored events of this chunk: the first chunk after the commit resumes, and every retry. Only then is the log searched for them.</param>
    /// <param name="events">The staged events of the chunk, in staging order.</param>
    /// <returns>The <see cref="Imports.ImportChunkAppendResult"/>.</returns>
    /// <remarks>
    /// An event that loses a constraint race since validation is reported as rejected and the rest of the chunk is
    /// committed. Events of this chunk that an interrupted commit already stored are recognized from their causation
    /// and never appended twice.
    /// </remarks>
    Task<Imports.ImportChunkAppendResult> AppendImportChunk(Concepts.Imports.ImportId importId, int chunkIndex, EventSequenceNumber committedFrom, bool mayBeCommitted, IReadOnlyList<Imports.ImportEventToAppend> events);
}
