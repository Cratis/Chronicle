// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Monads;

namespace Cratis.Chronicle.Storage.Sinks;

/// <summary>
/// Defines the storage for changes after events has been observed.
/// </summary>
public interface ISink
{
    /// <summary>
    /// Gets the <see cref="SinkTypeId"/> that identifies the store.
    /// </summary>
    SinkTypeId TypeId { get; }

    /// <summary>
    /// Gets a value indicating whether this sink supports watermark-conditional whole-instance replacement.
    /// </summary>
    bool SupportsIsolatedReplace => false;

    /// <summary>
    /// Gets a value indicating whether a bulk window is open on the sink, so writes are buffered in it.
    /// </summary>
    /// <remarks>
    /// A caller that wants its own writes in one window opens one only when none is open: beginning a window replaces an
    /// open one, and an open replay window is abandoned by it. Sinks that write every change straight away have no window
    /// and use the default implementation.
    /// </remarks>
    bool IsInBulkMode => false;

    /// <summary>
    /// Gets whether the sink keeps a time of day as text with every digit, in a store that otherwise keeps fewer.
    /// </summary>
    /// <remarks>
    /// The number <see cref="KeptTime"/> gives for such a time of day counts in a finer unit than the one the same store gives
    /// otherwise, so texts made from the two must not be mistaken for each other. A sink that wraps another must pass on the
    /// answer of the one it wraps.
    /// </remarks>
    bool KeepsTimeOfDayAsText => false;

    /// <summary>
    /// Tells whether this sink can commit the requested write and its applied position together, so a redelivered event
    /// is not applied twice and a retried partition is not lost.
    /// </summary>
    /// <param name="write">The kind of write for which the guarantee is requested.</param>
    /// <returns><see langword="true"/> when the sink guarantees it; <see langword="false"/> when it cannot.</returns>
    /// <remarks>
    /// <para>
    /// There is deliberately no default. Projection integrity is not an optional feature of a storage engine, so every sink states
    /// where it stands. Implement it with <see cref="ExactlyOnceApplication"/> over an <see cref="IAppliedPositions"/> that commits
    /// with the document. A sink that answers <see langword="false"/> is reported by the kernel for every projection that needs the guarantee.
    /// </para>
    /// <para>
    /// What was applied belongs to the physical destination it was written to, not to the read model: a replay, a branch and the live
    /// read model each keep their own positions, and promoting a replay promotes its positions with it.
    /// </para>
    /// <para>
    /// A sink that holds nothing durable, such as a preview or a rebuild of one partition, returns <see langword="true"/> because it
    /// is written once per run.
    /// </para>
    /// </remarks>
    Task<bool> CanGuaranteeExactlyOnceWrites(ExactlyOnceWrite write);

    /// <summary>
    /// Clears the position recorded by the sink for a root-join partition before starting its replay.
    /// </summary>
    /// <param name="partition">The observer partition to replay.</param>
    /// <param name="writer">The projection and sequence whose position to clear.</param>
    /// <returns>The clear operation, or a completed task when the sink keeps no root-join positions.</returns>
    Task ClearAppliedPartition(Key partition, ProjectionSinkWriter writer) => Task.CompletedTask;

    /// <summary>
    /// Revalidates database provenance before a retained pipeline starts another operation.
    /// </summary>
    /// <returns>The admission task.</returns>
    Task EnsureProvenance() => Task.CompletedTask;

    /// <summary>
    /// Gets a number for what the sink keeps of a time, so that a time and what is read back after storing it give the same number.
    /// </summary>
    /// <param name="time">The <see cref="TimeOnly"/>, <see cref="DateTime"/> or <see cref="DateTimeOffset"/>.</param>
    /// <returns>The number. Two times of the same type that the sink stores as the same value always have the same number.</returns>
    /// <remarks>
    /// Times with the same number are treated as one time, so a sink must not give the same number to times that are further apart than
    /// the precision it compares times by. That precision may be coarser than what it stores, when it compares stored times as coarsely.
    /// The default is for a sink that keeps every digit. A sink that stores fewer digits, or converts a time when storing it,
    /// must answer with what it stores, and a sink that wraps another must pass on the answer of the one it wraps.
    /// </remarks>
    long KeptTime(object time) => TimeValues.Ticks(time);

    /// <summary>
    /// Replaces an isolated instance unless its stored watermark is beyond the supplied watermark.
    /// </summary>
    /// <param name="key">The instance to replace.</param>
    /// <param name="state">The complete replacement state, or null to remove the instance.</param>
    /// <param name="watermark">The inclusive upper bound of the rebuilt state.</param>
    /// <returns>The outcome of the conditional replacement or removal.</returns>
    /// <remarks>
    /// The comparison and write are atomic against primary state, even during a replay. A stored watermark
    /// strictly beyond the supplied bound prevents the write; equality permits replacement. Replacement is
    /// whole-state, not a merge. Buffered writes already accepted for this instance must not overwrite it later.
    /// Removal leaves no tombstone; preventing an old event from recreating an absent instance requires a
    /// separately persisted replay floor.
    /// </remarks>
    /// <exception cref="NotSupportedException">The sink does not support isolated replacement.</exception>
    Task<IsolatedReplaceResult> ReplaceIsolated(Key key, ExpandoObject? state, EventSequenceNumber watermark) =>
        throw new NotSupportedException();

    /// <summary>
    /// Get the position of the last event the read model instance for a key has handled.
    /// </summary>
    /// <param name="key">Key of the read model instance.</param>
    /// <returns>
    /// <see cref="LastHandledPosition.NoRow"/> when there is no instance, <see cref="LastHandledPosition.At"/> the position
    /// the instance holds, or <see cref="LastHandledPosition.Unknown"/> when the sink cannot tell.
    /// </returns>
    /// <remarks>
    /// <para>
    /// The answer comes from the live read model, never from a replay container.
    /// </para>
    /// <para>
    /// The answer is a stored position, never one only held in memory. An implementation settles the writes this instance
    /// holds back before it reads, and throws when a held-back write failed. It neither claims nor reports those failures;
    /// they stay for the caller that owns the writes.
    /// </para>
    /// <para>
    /// A read that fails throws. It is never answered as <see cref="LastHandledPosition.NoRow"/> or
    /// <see cref="LastHandledPosition.Unknown"/>.
    /// </para>
    /// </remarks>
    Task<LastHandledPosition> GetLastHandledPosition(Key key) => Task.FromResult(LastHandledPosition.Unknown);

    /// <summary>
    /// Find a read model by key, or return an empty object if not found.
    /// </summary>
    /// <param name="key">Key of the read model to find.</param>
    /// <returns>A read model instance with the data from the source, or an empty object.</returns>
    Task<ExpandoObject?> FindOrDefault(Key key);

    /// <summary>
    /// Find a read model by key for a write made with the given <see cref="SinkWriteMode"/>.
    /// </summary>
    /// <param name="key">Key of the read model to find.</param>
    /// <param name="mode">The <see cref="SinkWriteMode"/> the instance is read for.</param>
    /// <returns>A read model instance with the data from the source, or null.</returns>
    /// <remarks>
    /// For <see cref="SinkWriteMode.FencedGlobal"/> the instance carries the bookkeeping the fenced write is checked against
    /// (<see cref="WellKnownProperties.Revision"/>, <see cref="WellKnownProperties.Incarnation"/> and <see cref="WellKnownProperties.LastHandledByNamespace"/>).
    /// The default implementation ignores the mode, as sinks without the concept do.
    /// </remarks>
    Task<ExpandoObject?> FindOrDefault(Key key, SinkWriteMode mode) => FindOrDefault(key);

    /// <summary>
    /// Finds a read model by key in the primary container, even while a replay rebuilds another container.
    /// </summary>
    /// <param name="key">Key of the read model to find.</param>
    /// <returns>The primary instance, or null if the key is absent.</returns>
    /// <exception cref="ReadModelPrimaryIsChanging">Replay promotion prevents a reliable read of the primary container.</exception>
    /// <remarks>This query-side read does not use the projection's replay state or pending bulk writes.</remarks>
    Task<ExpandoObject?> FindInPrimaryOrDefault(Key key);

    /// <summary>
    /// Find the root key of a read model that contains a child with the specified value at the given property path.
    /// </summary>
    /// <param name="childPropertyPath">The property path to the child property (e.g., "configurations.configurationId").</param>
    /// <param name="childValue">The value to search for.</param>
    /// <returns>An <see cref="Option{T}"/> containing the root key if found, otherwise None.</returns>
    /// <remarks>
    /// This method is used to resolve parent keys when projecting nested children.
    /// For optimal performance, ensure the child property path has an index defined using <c language="csharp">[Index]</c> attribute.
    /// </remarks>
    Task<Option<Key>> TryFindRootKeyByChildValue(PropertyPath childPropertyPath, object childValue);

    /// <summary>
    /// Gets whether a root-level join of the given value would write to at least one existing read model instance.
    /// </summary>
    /// <param name="joinOnProperty">The property the join matches on.</param>
    /// <param name="joinValue">The join value, as the join write receives it.</param>
    /// <returns>True if the join write would match an instance; otherwise false.</returns>
    /// <remarks>
    /// A sink should answer with the predicate and value conversion its own join write uses. The default answers with
    /// <see cref="TryFindRootKeyByChildValue"/>.
    /// </remarks>
    async Task<bool> HasJoinMatch(PropertyPath joinOnProperty, object joinValue) =>
        (await TryFindRootKeyByChildValue(joinOnProperty, joinValue)).TryGetValue(out _);

    /// <summary>
    /// Gets whether a root-level join of the given value would write to an instance once this sink stores it.
    /// </summary>
    /// <param name="joinOnProperty">The property the join matches on.</param>
    /// <param name="joinValue">The join value, as the join write receives it.</param>
    /// <param name="key">The <see cref="Key"/> of the instance.</param>
    /// <param name="instance">The instance, which this sink does not have to hold yet.</param>
    /// <returns>True if the join write would match the instance; otherwise false.</returns>
    /// <remarks>
    /// Read-only. A sink should convert the instance as <see cref="ReplaceIsolated"/> stores it and answer with the predicate
    /// its own join write uses. The default is true, for a sink that cannot tell.
    /// </remarks>
    Task<bool> WouldMatchJoin(PropertyPath joinOnProperty, object joinValue, Key key, ExpandoObject instance) => Task.FromResult(true);

    /// <summary>
    /// Find a root containing the child only within the specified read model instance.
    /// </summary>
    /// <param name="childPropertyPath">The property path to the child's identifier.</param>
    /// <param name="childValue">The child identifier to match.</param>
    /// <param name="rootKey">The root instance to search.</param>
    /// <returns>The matching root key, or None when the root does not hold the child or scoped lookup is unsupported.</returns>
    Task<Option<Key>> TryFindRootKeyByChildValueInRoot(PropertyPath childPropertyPath, object childValue, Key rootKey) =>
        Task.FromResult(Option<Key>.None());

    /// <summary>
    /// Find the keys of the read models that hold the child a <see cref="ChildRemovedFromAll"/> change would remove.
    /// </summary>
    /// <param name="childRemoved">The <see cref="ChildRemovedFromAll"/> change.</param>
    /// <returns>The keys of every read model holding the child; empty when none does or the sink cannot tell.</returns>
    /// <remarks>
    /// Read-only and using the same predicate as the removal. Only used while the projection is watched.
    /// </remarks>
    Task<IReadOnlyCollection<Key>> FindKeysHoldingChild(ChildRemovedFromAll childRemoved) => Task.FromResult<IReadOnlyCollection<Key>>([]);

    /// <summary>
    /// Update or insert read model based on key.
    /// </summary>
    /// <param name="key">Key of the read model to upsert.</param>
    /// <param name="changeset">All changes in the form of a <see cref="Changeset{Event, ExpandoObject}"/>.</param>
    /// <param name="eventSequenceNumber">The sequence number of the event that caused the changes.</param>
    /// <returns>A collection of <see cref="FailedPartition"/> if any partitions failed.</returns>
    Task<IEnumerable<FailedPartition>> ApplyChanges(Key key, IChangeset<AppendedEvent, ExpandoObject> changeset, EventSequenceNumber eventSequenceNumber);

    /// <summary>
    /// Update or insert read model based on key, controlling how the read model's last handled event sequence
    /// number watermark participates in the write.
    /// </summary>
    /// <param name="key">Key of the read model to upsert.</param>
    /// <param name="changeset">All changes in the form of a <see cref="Changeset{Event, ExpandoObject}"/>.</param>
    /// <param name="eventSequenceNumber">The sequence number of the event that caused the changes.</param>
    /// <param name="mode">The <see cref="SinkWriteMode"/> to apply the changes with.</param>
    /// <returns>A collection of <see cref="FailedPartition"/> if any partitions failed.</returns>
    /// <remarks>
    /// A crash on the catch-up path resumes the job step from its last durable checkpoint and re-delivers every
    /// event handled since, bypassing the observer's cursor filter. Read-modify-write changes — accumulators and
    /// reducer folds — are corrupted by that redelivery. <see cref="SinkWriteMode.OnlyWhenAdvancingWatermark"/>
    /// makes the write conditional on the incoming sequence number being beyond the stored watermark, which turns
    /// the redelivery into a no-op. The default implementation ignores the mode so that a sink written against the
    /// previous contract keeps compiling and behaving exactly as before; implement it to opt in to the guard.
    /// </remarks>
    Task<IEnumerable<FailedPartition>> ApplyChanges(Key key, IChangeset<AppendedEvent, ExpandoObject> changeset, EventSequenceNumber eventSequenceNumber, SinkWriteMode mode) =>
        ApplyChanges(key, changeset, eventSequenceNumber);

    /// <summary>
    /// Apply changes with a confirmed write outcome, never leaving them buffered in a bulk window.
    /// </summary>
    /// <param name="key">Key of the read model to upsert.</param>
    /// <param name="changeset">The changes to apply.</param>
    /// <param name="eventSequenceNumber">The sequence number of the event that caused the changes.</param>
    /// <param name="mode">The <see cref="SinkWriteMode"/> to apply the changes with.</param>
    /// <returns>Failures from drained buffered writes and from the requested write.</returns>
    /// <remarks>
    /// Sinks that do not buffer writes can use the default implementation. An unknown outcome of the requested
    /// write must throw. An unknown drained batch outcome may instead be reported as failures for all affected keys.
    /// Buffered outcomes are reported once; an exceptional exit must retain any failures not reported to a caller.
    /// </remarks>
    Task<IEnumerable<FailedPartition>> ApplyChangesImmediately(Key key, IChangeset<AppendedEvent, ExpandoObject> changeset, EventSequenceNumber eventSequenceNumber, SinkWriteMode mode) =>
        ApplyChanges(key, changeset, eventSequenceNumber, mode);

    /// <summary>
    /// Apply changes and report whether the watermark guard prevented the write.
    /// </summary>
    /// <param name="key">Key of the read model to upsert.</param>
    /// <param name="changeset">The changes to apply.</param>
    /// <param name="eventSequenceNumber">The sequence number of the event that caused the changes.</param>
    /// <param name="mode">The <see cref="SinkWriteMode"/> to apply the changes with.</param>
    /// <returns>The write result.</returns>
    async Task<SinkWriteResult> ApplyChangesWithResult(Key key, IChangeset<AppendedEvent, ExpandoObject> changeset, EventSequenceNumber eventSequenceNumber, SinkWriteMode mode) =>
        SinkWriteResult.Applied(await ApplyChanges(key, changeset, eventSequenceNumber, mode));

    /// <summary>
    /// Apply changes immediately and report whether the watermark guard prevented the write.
    /// </summary>
    /// <param name="key">Key of the read model to upsert.</param>
    /// <param name="changeset">The changes to apply.</param>
    /// <param name="eventSequenceNumber">The sequence number of the event that caused the changes.</param>
    /// <param name="mode">The <see cref="SinkWriteMode"/> to apply the changes with.</param>
    /// <returns>The requested write's outcome and failures from it and drained buffered writes.</returns>
    async Task<SinkWriteResult> ApplyChangesImmediatelyWithResult(Key key, IChangeset<AppendedEvent, ExpandoObject> changeset, EventSequenceNumber eventSequenceNumber, SinkWriteMode mode) =>
        SinkWriteResult.Applied(await ApplyChangesImmediately(key, changeset, eventSequenceNumber, mode));

    /// <summary>
    /// Apply changes and, when supported, record a claim on the keyed row with the write.
    /// </summary>
    /// <remarks>
    /// Callers must not deliver overlapping events for the same partition, and must release the claim when every write of the
    /// event is done. The claim of a later event is never removed by an earlier one, so claims that are not released stay on the row.
    /// </remarks>
    /// <param name="key">The key of the read model to upsert.</param>
    /// <param name="changeset">The changes to apply.</param>
    /// <param name="eventSequenceNumber">The sequence number of the event that caused the changes.</param>
    /// <param name="mode">The write mode.</param>
    /// <param name="claim">The identity of the requested write.</param>
    /// <param name="immediately">Whether the write must bypass bulk buffering.</param>
    /// <returns>The write and claim outcomes.</returns>
    async Task<SinkClaimResult> ApplyChangesWithClaim(Key key, IChangeset<AppendedEvent, ExpandoObject> changeset, EventSequenceNumber eventSequenceNumber, SinkWriteMode mode, SinkWriteClaim claim, bool immediately = false) =>
        new(
            immediately
                ? await ApplyChangesImmediatelyWithResult(key, changeset, eventSequenceNumber, mode)
                : await ApplyChangesWithResult(key, changeset, eventSequenceNumber, mode),
            SinkClaimOutcome.NotStored);

    /// <summary>
    /// Check whether the keyed row holds the claim.
    /// </summary>
    /// <param name="key">The row to check.</param>
    /// <param name="claim">The claim to check for.</param>
    /// <returns>True if the claim is stored on the row.</returns>
    Task<bool> HasClaim(Key key, SinkWriteClaim claim) => Task.FromResult(false);

    /// <summary>
    /// Remove the specified claims from the specified rows without changing the read models.
    /// </summary>
    /// <param name="keys">The keys of the rows to release claims from.</param>
    /// <param name="claims">The claims to release.</param>
    /// <returns>A task that represents the release.</returns>
    Task ReleaseClaims(IReadOnlyCollection<Key> keys, IReadOnlyCollection<SinkWriteClaim> claims) => Task.CompletedTask;

    /// <summary>
    /// Apply a root-join cycle and record its event position atomically.
    /// </summary>
    /// <param name="key">Key of the read model to upsert.</param>
    /// <param name="changeset">The changes to apply.</param>
    /// <param name="eventSequenceNumber">The sequence number of the event that caused the changes.</param>
    /// <param name="writer">The projection and sequence owning the applied position.</param>
    /// <returns>The write result.</returns>
    /// <remarks>
    /// A sink that keeps no root-join positions, because its writes are idempotent or never stored, can use the default implementation.
    /// </remarks>
    Task<SinkWriteResult> ApplyRootJoinChanges(Key key, IChangeset<AppendedEvent, ExpandoObject> changeset, EventSequenceNumber eventSequenceNumber, ProjectionSinkWriter writer) =>
        ApplyChangesWithResult(key, changeset, eventSequenceNumber, SinkWriteMode.ExactlyOnceRootJoins);

    /// <summary>
    /// Begin handling an event, before anything is read or written for it.
    /// </summary>
    /// <param name="owner">The projection or reducer handling the event.</param>
    /// <param name="partition">The partition the event is delivered for.</param>
    /// <param name="position">The sequence number of the event.</param>
    /// <param name="sharesDocuments">Whether several partitions of the owner can write the same read model instance.</param>
    /// <returns>The event to name in its writes, or null when the sink does not need to know.</returns>
    /// <remarks>
    /// Only a sink that queues writes needs this. MongoDB does, and refuses an event that started after a queued write that is
    /// rejected. It queues for one owner at a time: a second one makes it write what is queued, which this call waits for.
    /// SQL, in-memory and graph sinks write every change straight away and use the default implementation.
    /// </remarks>
    ValueTask<SinkEvent?> BeginEvent(ProjectionId owner, Key partition, EventSequenceNumber position, bool sharesDocuments) => ValueTask.FromResult<SinkEvent?>(null);

    /// <summary>
    /// Apply changes that belong to an event started with <see cref="BeginEvent"/>.
    /// </summary>
    /// <param name="sinkEvent">The event the changes belong to.</param>
    /// <param name="key">Key of the read model to upsert.</param>
    /// <param name="changeset">The changes to apply.</param>
    /// <param name="eventSequenceNumber">The sequence number of the event that caused the changes.</param>
    /// <param name="mode">The <see cref="SinkWriteMode"/> to apply the changes with.</param>
    /// <param name="immediately">Whether the changes must be written before the call returns, instead of being queued.</param>
    /// <returns>The write result, which is refused when the event has to be handled again.</returns>
    /// <remarks>
    /// The event can differ from the one that caused the changes, as when a waiting change is saved by a later event.
    /// MongoDB reports a failure for the event named here, as that is the one being delivered. SQL, in-memory and graph sinks
    /// never refuse an event and ignore it.
    /// </remarks>
    Task<SinkWriteResult> ApplyChangesFor(SinkEvent sinkEvent, Key key, IChangeset<AppendedEvent, ExpandoObject> changeset, EventSequenceNumber eventSequenceNumber, SinkWriteMode mode, bool immediately) =>
        immediately
            ? ApplyChangesImmediatelyWithResult(key, changeset, eventSequenceNumber, mode)
            : ApplyChangesWithResult(key, changeset, eventSequenceNumber, mode);

    /// <summary>
    /// Give back failures that could not be reported to their observer, so they are not lost.
    /// </summary>
    /// <param name="owner">The projection or reducer reporting the failures, or null for a writer without an owner.</param>
    /// <param name="failures">The failures the observer did not accept.</param>
    /// <remarks>
    /// MongoDB hands each of them out once more with the next failures it reports, unless its partition has been retried since.
    /// SQL, in-memory and graph sinks report a failure to the one who wrote, so they have nothing to keep.
    /// </remarks>
    void ReturnFailures(ProjectionId? owner, IEnumerable<FailedPartition> failures)
    {
    }

    /// <summary>
    /// Begin bulk operation mode.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    Task BeginBulk();

    /// <summary>
    /// Join the open bulk window, or begin one when none is open.
    /// </summary>
    /// <remarks>
    /// Resuming work whose writers may still be running must not replace their window: replacing it discards the writes
    /// they queued in it, and a writer that has not confirmed the window yet cannot tell.
    /// </remarks>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    Task ResumeBulk() => BeginBulk();

    /// <summary>
    /// Drain buffered writes while keeping the bulk window open.
    /// </summary>
    /// <returns>The window identity and unreported buffered write failures.</returns>
    Task<BulkFlushResult> FlushBulk() => Task.FromResult(new BulkFlushResult(null, []));

    /// <summary>Drain buffered writes and take failures of the specified projection or reducer and unnamed writes.</summary>
    /// <param name="owner">The projection or reducer draining the sink.</param>
    /// <returns>The window identity and failures that could be taken.</returns>
    Task<BulkFlushResult> FlushBulk(ProjectionId owner) => FlushBulk();

    /// <summary>
    /// End bulk operation mode.
    /// </summary>
    /// <returns>The unreported partitions whose buffered writes failed, including those from the final flush.</returns>
    Task<IEnumerable<FailedPartition>> EndBulk();

    /// <summary>
    /// End bulk operation mode within a shutdown deadline.
    /// </summary>
    /// <param name="cancellationToken">The token bounding the drain.</param>
    /// <returns>Failed partitions, including batches whose outcome is unknown after cancellation.</returns>
    Task<IEnumerable<FailedPartition>> EndBulk(CancellationToken cancellationToken) => EndBulk();

    /// <summary>End bulk mode and take failures of the specified projection or reducer and unnamed writes.</summary>
    /// <param name="owner">The projection or reducer ending the window.</param>
    /// <returns>The failures that could be taken.</returns>
    Task<IEnumerable<FailedPartition>> EndBulk(ProjectionId owner) => EndBulk();

    /// <summary>End bulk mode within a shutdown deadline for the given projection or reducer.</summary>
    /// <param name="owner">The projection or reducer ending the window.</param>
    /// <param name="cancellationToken">The token bounding the drain.</param>
    /// <returns>The failures that could be taken.</returns>
    Task<IEnumerable<FailedPartition>> EndBulk(ProjectionId owner, CancellationToken cancellationToken) => EndBulk(cancellationToken);

    /// <summary>
    /// Enter replay state.
    /// </summary>
    /// <param name="context">The <see cref="ReplayContext"/> for the replay.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    Task BeginReplay(ReplayContext context);

    /// <summary>
    /// Re-enter replay state.
    /// </summary>
    /// <param name="context">The <see cref="ReplayContext"/> for the replay.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    Task ResumeReplay(ReplayContext context);

    /// <summary>
    /// End replay state and put the rebuilt read model in place.
    /// </summary>
    /// <remarks>
    /// Returning means that the rebuilt read model is live, or that the replay wrote nothing to put in place. That holds
    /// for every process ending the same replay, also when another process does the work: the caller then forgets the
    /// replay, and what is unfinished at that point cannot be tried again.
    /// <para>
    /// Throwing means that the read model from before the replay is live, or that the outcome is unknown. Calling it again
    /// with the same context must be safe, and must finish the replay or confirm that it is finished.
    /// </para>
    /// </remarks>
    /// <param name="context">The <see cref="ReplayContext"/> for the replay.</param>
    /// <returns>The partitions whose writes failed during the final flush.</returns>
    Task<IEnumerable<FailedPartition>> EndReplay(ReplayContext context);

    /// <summary>Ends replay and takes failures for the given owner and unnamed writes.</summary>
    /// <param name="context">The replay being ended.</param>
    /// <param name="owner">The projection or reducer ending the replay.</param>
    /// <returns>The failures that could be taken.</returns>
    Task<IEnumerable<FailedPartition>> EndReplay(ReplayContext context, ProjectionId owner) => EndReplay(context);

    /// <summary>
    /// Stop writing to the replay container for a replay that was abandoned or that another silo has already ended and promoted.
    /// </summary>
    /// <remarks>
    /// A sink that keeps its replay state per process stays in replay mode until it is told otherwise, sending every
    /// later write to a container that nothing reads. Sinks without a replay container have nothing to leave.
    /// <para>
    /// The read model is served again once this returns. A sink that cannot put a read model in place, either the rebuilt
    /// one or the one from before the replay, must throw: the observer then stays in replay instead of continuing on a read
    /// model that is missing. What only the abandoned replay applied must not hide an event from the read model that is live.
    /// </para>
    /// </remarks>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    Task LeaveReplay() => Task.CompletedTask;

    /// <summary>Leaves replay without consuming failures of other projections or reducers.</summary>
    /// <param name="owner">The projection or reducer leaving replay.</param>
    /// <returns>Awaitable task.</returns>
    Task LeaveReplay(ProjectionId owner) => LeaveReplay();

    /// <summary>
    /// Remove a read model occurrence container from the sink.
    /// </summary>
    /// <param name="containerName">The <see cref="ReadModelContainerName"/> to remove.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    Task Remove(ReadModelContainerName containerName);

    /// <summary>
    /// Remove the rehearsal's container, reporting any condition that prevents deletion.
    /// </summary>
    /// <param name="containerName">The rehearsal's suffixed container name.</param>
    /// <returns>Awaitable task.</returns>
    Task RemoveForRehearsalDiscard(ReadModelContainerName containerName) => Remove(containerName);

    /// <summary>
    /// Prepare the sink for an initial run.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    /// <remarks>
    /// Typically the sink will clear out any existing data. This is to be able to guarantee
    /// the idempotency of the projection.
    /// </remarks>
    Task PrepareInitialRun();

    /// <summary>
    /// Ensure that all required indexes are created on the sink.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    /// <remarks>
    /// This method is called during projection registration to ensure that all indexes
    /// defined on the read model are created. This is important for performance when
    /// using nested children with <c language="csharp">UsingParentKeyFromContext</c>.
    /// </remarks>
    Task EnsureIndexes();

    /// <summary>
    /// Get instances from the sink.
    /// </summary>
    /// <param name="occurrence">Optional <see cref="ReadModelContainerName"/> of the occurrence to get instances from. If not provided, gets from the default/current model.</param>
    /// <param name="skip">Number of instances to skip.</param>
    /// <param name="take">Number of instances to take.</param>
    /// <returns>Instances ordered by their key within the sink, and the total count.</returns>
    /// <exception cref="ReadModelPrimaryIsChanging">Replay promotion prevents a reliable read of the primary container.</exception>
    /// <remarks>
    /// Re-reading a page is repeatable while membership stays unchanged. Offset paging does not provide
    /// a consistent walk if instances are inserted or deleted between page reads.
    /// </remarks>
    Task<ReadModelInstances> GetInstances(ReadModelContainerName? occurrence = null, int skip = 0, int take = 50);

    /// <summary>
    /// Observe changes to instances in the sink.
    /// </summary>
    /// <param name="occurrence">Optional <see cref="ReadModelContainerName"/> of the occurrence to observe. If not provided, observes from the default/current model.</param>
    /// <param name="skip">Number of instances to skip.</param>
    /// <param name="take">Number of instances to observe.</param>
    /// <returns>An observable stream of instance collections ordered by key within the sink.</returns>
    /// <remarks>Insertions or deletions can shift the boundaries of an observed offset page.</remarks>
    IObservable<IEnumerable<ExpandoObject>> ObserveInstances(ReadModelContainerName? occurrence = null, int skip = 0, int take = 50);

    /// <summary>
    /// Get instances from the sink, controlling whether roots stored as uninitialized are returned.
    /// </summary>
    /// <param name="occurrence">Optional <see cref="ReadModelContainerName"/> of the occurrence to get instances from.</param>
    /// <param name="skip">Number of instances to skip.</param>
    /// <param name="take">Number of instances to take.</param>
    /// <param name="visibility">The <see cref="ReadModelInstanceVisibility"/> to apply.</param>
    /// <returns>Instances ordered by their key within the sink, and the total count.</returns>
    /// <exception cref="ReadModelPrimaryIsChanging">Replay promotion prevents a reliable read of the primary container.</exception>
    /// <remarks>
    /// The overload without a visibility is the <see cref="ReadModelInstanceVisibility.InitializedOnly"/> contract. The default
    /// implementation ignores the visibility so that a sink written against the previous contract keeps compiling.
    /// </remarks>
    Task<ReadModelInstances> GetInstances(ReadModelContainerName? occurrence, int skip, int take, ReadModelInstanceVisibility visibility) =>
        GetInstances(occurrence, skip, take);

    /// <summary>
    /// Observe changes to instances in the sink, controlling whether roots stored as uninitialized are returned.
    /// </summary>
    /// <param name="occurrence">Optional <see cref="ReadModelContainerName"/> of the occurrence to observe.</param>
    /// <param name="skip">Number of instances to skip.</param>
    /// <param name="take">Number of instances to observe.</param>
    /// <param name="visibility">The <see cref="ReadModelInstanceVisibility"/> to apply.</param>
    /// <returns>An observable stream of instance collections ordered by key within the sink.</returns>
    /// <remarks>The default implementation ignores the visibility, like <see cref="GetInstances(ReadModelContainerName?, int, int, ReadModelInstanceVisibility)"/>.</remarks>
    IObservable<IEnumerable<ExpandoObject>> ObserveInstances(ReadModelContainerName? occurrence, int skip, int take, ReadModelInstanceVisibility visibility) =>
        ObserveInstances(occurrence, skip, take);
}
