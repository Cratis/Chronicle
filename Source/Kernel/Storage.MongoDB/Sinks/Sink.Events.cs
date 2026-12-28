// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Dynamic;
using System.Runtime.CompilerServices;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <content>
/// The events the writes of the <see cref="Sink"/> belong to, so a rejected write can take back the events that were computed from it.
/// </content>
public partial class Sink
{
    /// <summary>
    /// The events that are being handled now. Guarded by <see cref="_bulkLock"/>.
    /// </summary>
    readonly HashSet<QueuedEvent> _openEvents = [];

    /// <summary>
    /// The projections that had an event open in the current window. Guarded by <see cref="_bulkLock"/>.
    /// </summary>
    /// <remarks>
    /// A projection stays here until the window ends, also after its event has ended.
    /// </remarks>
    readonly HashSet<ProjectionId> _windowOwners = [];

    /// <summary>
    /// Where each partition has to be handled again from. Guarded by <see cref="_bulkLock"/>.
    /// </summary>
    readonly Dictionary<(ProjectionId Owner, Key Partition), EventFailure> _eventFailures = [];

    /// <summary>
    /// Live failures nobody had reported when a replay handled their partitions again. Guarded by <see cref="_bulkLock"/>.
    /// </summary>
    /// <remarks>
    /// A promoted replay holds those events. The collection of a replay that is given up does not become the read model, so the failures are reported then.
    /// </remarks>
    readonly Dictionary<(ProjectionId Owner, Key Partition), FailedPartition> _failuresCoveredByReplay = [];

    /// <summary>
    /// Whether a rejection dropped cached state while other writes were unfinished, so the next read waits for them. Guarded by <see cref="_bulkLock"/>.
    /// </summary>
    bool _readsMustSettle;

    /// <summary>
    /// Gets how long a failure that was handed out can still be returned after the window it belongs to was replaced.
    /// </summary>
    internal TimeSpan FailureReturnTimeout { get; init; } = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Gets whether something queued or sent has no outcome yet. Read it under <see cref="_bulkLock"/>.
    /// </summary>
    bool HasUnfinishedWrites => _bulkOperations.Count > 0 || _inFlight.Count > 0;

    /// <inheritdoc/>
    /// <remarks>
    /// The event is registered before the wait, so a rejection that happens during the wait refuses it. Nothing is locked while
    /// waiting: an event of another projection goes on writing meanwhile. The wait has a deadline. The batches go on after it, and
    /// their outcomes are reported as usual.
    /// </remarks>
    /// <exception cref="BulkWindowLost">Earlier writes did not settle in time, so the event was not opened.</exception>
    public async ValueTask<SinkEvent?> BeginEvent(ProjectionId owner, Key partition, EventSequenceNumber position, bool sharesDocuments)
    {
        _bulkCancellation.Token.ThrowIfCancellationRequested();
        await WaitForWindowAdmission();
        var sinkEvent = new QueuedEvent(this, owner, partition, position, sharesDocuments);
        EventFailure? retried = null;
        bool mustSettle;
        lock (_bulkLock)
        {
            if (_eventFailures.TryGetValue(sinkEvent.FailureKey, out var failure))
            {
                if (position.Value <= failure.Partition.EventSequenceNumber.Value)
                {
                    retried = failure;
                }
                else if (failure.Blocks)
                {
                    // The observer has not come back to the failed event yet, so this one would be counted before it and again after it.
                    sinkEvent.Refusal = failure.Partition with { IsRefusalOnly = failure.HasBeenTaken || failure.Partition.IsRefusalOnly };
                }
            }

            _openEvents.Add(sinkEvent);
            if (_bulkWindowId is not null && _windowOwners.Add(owner) && _windowOwners.Count > 1)
            {
                StopQueueing();
            }

            mustSettle = HasUnfinishedWrites && (retried is not null || !_isBulkMode);
        }

        try
        {
            // Failures stay in the ledger. They can belong to another projection, which takes them with its next flush.
            if (mustSettle) await DrainBulk().WaitAsync(BulkWindowWaitTimeout, _bulkCancellation.Token);
        }
        catch (TimeoutException)
        {
            sinkEvent.Dispose();
            throw new BulkWindowLost("earlier bulk writes did not settle before the event opened");
        }
        catch
        {
            sinkEvent.Dispose();
            throw;
        }

        if (retried is not null) ForgetRetriedFailure(sinkEvent, retried);
        return sinkEvent;
    }

    /// <inheritdoc/>
    public async Task<SinkWriteResult> ApplyChangesFor(
        SinkEvent sinkEvent,
        Key key,
        IChangeset<AppendedEvent, ExpandoObject> changeset,
        EventSequenceNumber eventSequenceNumber,
        SinkWriteMode mode,
        bool immediately)
    {
        if (sinkEvent is not QueuedEvent queuedEvent)
        {
            return immediately
                ? await ApplyChangesImmediatelyWithResult(key, changeset, eventSequenceNumber, mode)
                : await ApplyChangesWithResult(key, changeset, eventSequenceNumber, mode);
        }

        SinkWriteResult result;
        try
        {
            // The same choice an unnamed write makes, see ApplyChangesWithResult. It is made once: a write that starts outside a queueing
            // window is made directly, also when a window opens before it is sent.
            var writeNow = immediately || !_isBulkMode || mode == SinkWriteMode.ExactlyOnce || IsGuardedWithUnknownWatermark(key, eventSequenceNumber, mode);
            result = writeNow
                ? await WriteImmediatelyFor(queuedEvent, key, changeset, eventSequenceNumber, mode)
                : await ApplyChangesCore(key, changeset, eventSequenceNumber, mode, sinkEvent: queuedEvent);
        }
        catch (SinkWriteRefused)
        {
            result = SinkWriteResult.Refused([]);
        }

        // Claimed only on a returning path: an exception leaves the outcomes in the ledger for the next drain or EndBulk.
        // Another writer can have waited for a batch with this projection's failures, so those are taken as well.
        FailedPartition[] failures = [.. TakeBulkFailures(_unreportedBulkOutcomes.Keys, owner: queuedEvent.Owner, settled: queuedEvent.Settled), .. result.FailedPartitions];
        lock (_bulkLock)
        {
            // Its own queued write can have been rejected too. The event reports itself when it ends, so not here.
            return queuedEvent.IsDropped
                ? SinkWriteResult.Refused(failures.Where(failure => failure.EventSourceId != queuedEvent.Partition).ToArray())
                : result with { FailedPartitions = failures };
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Each return makes the failure available for the next report. It is dropped when its partition has been retried, as that retry started
    /// at or before the failed event. The observer can return it after the window was replaced, for <see cref="FailureReturnTimeout"/>.
    /// </remarks>
    public void ReturnFailures(ProjectionId? owner, IEnumerable<FailedPartition> failures)
    {
        lock (_bulkLock)
        {
            foreach (var returned in failures)
            {
                var projection = returned.Owner ?? owner;
                if (projection is null || (owner is not null && owner != projection)) continue;
                if (_eventFailures.TryGetValue((projection, returned.EventSourceId), out var failure) &&
                    returned.EventSequenceNumber.Value == failure.Partition.EventSequenceNumber.Value)
                {
                    failure.Return();
                }
            }
        }
    }

    /// <summary>
    /// Stops queueing for the rest of the window, as writes of two projections must not wait in one queue. Call it under <see cref="_bulkLock"/>.
    /// </summary>
    /// <remarks>
    /// The window itself stays open, so it can still be flushed and ended. What is queued is sent by whoever waits for it next.
    /// </remarks>
    void StopQueueing()
    {
        _isBulkMode = false;
        ClearBulkState();
    }

    /// <summary>
    /// Starts the owners of a new window with those of the events that are open already. Call it under <see cref="_bulkLock"/>.
    /// </summary>
    /// <remarks>
    /// An event that began before the window may have written directly, so a rejection must never refuse it on behalf of another projection.
    /// </remarks>
    /// <returns>True if the window may queue writes.</returns>
    bool SeedWindowOwners()
    {
        _windowOwners.Clear();
        _windowOwners.UnionWith(_openEvents.Select(sinkEvent => sinkEvent.Owner));
        return _windowOwners.Count <= 1;
    }

    /// <summary>
    /// Discards the queue without reporting ended events, which come again from the durable checkpoint.
    /// Call it under <see cref="_bulkLock"/>.
    /// </summary>
    void DiscardQueuedWrites()
    {
        var discarded = _bulkOperationMetadata.Values.Select(metadata => metadata.Event).OfType<QueuedEvent>().ToHashSet();
        var owners = discarded.Select(sinkEvent => sinkEvent.Owner).ToHashSet();
        foreach (var sinkEvent in _openEvents)
        {
            if (!sinkEvent.IsDropped && (discarded.Contains(sinkEvent) || (sinkEvent.SharesDocuments && owners.Contains(sinkEvent.Owner))))
            {
                Refuse(sinkEvent);
            }
        }

        ClearBulkOperations();
    }

    /// <summary>
    /// Ends the partition blocks of the window without losing its reports. Call it under <see cref="_bulkLock"/>.
    /// </summary>
    /// <param name="purge">Whether to drop records already unblocked by a previous transition.</param>
    /// <param name="owner">The projection whose window ends; null for every projection.</param>
    /// <remarks>
    /// A failure nobody has taken, or that was returned, goes on blocking. Its observer has not recorded it and still delivers later events, which
    /// would be written now and once more when the partition is handled again from the failed event.
    /// </remarks>
    void StopBlockingEventFailures(bool purge, ProjectionId? owner = null)
    {
        if (purge)
        {
            foreach (var (key, failure) in _eventFailures)
            {
                if (!failure.Blocks && !failure.IsWaitingToBeTaken && !failure.CanBeReturned(FailureReturnTimeout)) _eventFailures.Remove(key);
            }
        }

        foreach (var (key, failure) in _eventFailures)
        {
            if (failure.HasBeenTaken && !failure.IsWaitingToBeTaken && (owner is null || key.Owner == owner)) failure.Blocks = false;
        }
    }

    /// <summary>
    /// Ends the partition blocks a replay leaves behind when nothing will report them. Call it under <see cref="_bulkLock"/>.
    /// </summary>
    /// <remarks>
    /// A replay that is given up drops the reports of its writes with the collection they were for. Blocking on such a failure would
    /// restart a live partition from an event its own collection already holds. An open event still reports itself when it ends.
    /// </remarks>
    void StopBlockingUnreportedReplayFailures()
    {
        var reported = _unreportedBulkOutcomes.Values
            .SelectMany(outcome => outcome.Failures)
            .Where(failure => failure.Owner is not null)
            .Select(failure => (failure.Owner!, failure.EventSourceId))
            .ToHashSet();

        // A batch that is still resending its other writes reports its rejections when it is done.
        foreach (var failure in _inFlight.SelectMany(batch => FailuresOfOperations(batch).Concat(batch.RefusedEvents)))
        {
            if (failure.Owner is { } owner) reported.Add((owner, failure.EventSourceId));
        }

        foreach (var (key, failure) in _eventFailures)
        {
            if (!failure.IsWaitingToBeTaken && !reported.Contains(key)) failure.Blocks = false;
        }
    }

    /// <summary>
    /// Makes the live failures a replay covered available for reporting again, as the replay was given up. Call it under <see cref="_bulkLock"/>.
    /// </summary>
    void RestoreFailuresCoveredByReplay()
    {
        foreach (var (key, failure) in _failuresCoveredByReplay)
        {
            // The position of a failure from the replay says nothing about the live collection.
            if (_eventFailures.TryGetValue(key, out var known) && !known.IsFromReplay) continue;
            var restored = new EventFailure(failure, isFromReplay: false);
            restored.LeaveUntaken();
            _eventFailures[key] = restored;
        }

        _failuresCoveredByReplay.Clear();
    }

    /// <summary>
    /// Forgets the live failures a promoted replay holds the events of. Call it under <see cref="_bulkLock"/>.
    /// </summary>
    /// <param name="owner">The projection whose replay was promoted; null for every projection.</param>
    /// <remarks>
    /// Another projection of the same read model can still give up its own replay, and then its failures have to be reported.
    /// </remarks>
    void ForgetFailuresCoveredByReplay(ProjectionId? owner)
    {
        foreach (var key in _failuresCoveredByReplay.Keys)
        {
            if (owner is null || key.Owner == owner) _failuresCoveredByReplay.Remove(key);
        }
    }

    /// <summary>
    /// Forgets the failures of a replay that is given up, so returning one does not report it for the live collection. Call it under <see cref="_bulkLock"/>.
    /// </summary>
    /// <param name="owner">The projection giving up its replay; null for every projection.</param>
    /// <remarks>
    /// One that waits to be handed out again can come from a replay that was promoted, so it stays.
    /// </remarks>
    void ForgetFailuresOfDiscardedReplay(ProjectionId? owner)
    {
        foreach (var (key, failure) in _eventFailures)
        {
            if (failure.IsFromReplay && !failure.Blocks && !failure.IsWaitingToBeTaken && (owner is null || key.Owner == owner)) _eventFailures.Remove(key);
        }
    }

    /// <summary>
    /// Remembers that a reporter has taken a failure, so it can be returned if it is not accepted. Call it under <see cref="_bulkLock"/>.
    /// </summary>
    /// <param name="failure">The failure that was taken.</param>
    void RememberTaken(FailedPartition failure)
    {
        if (failure.Owner is not { } projection) return;
        var key = (projection, failure.EventSourceId);
        if (!_eventFailures.TryGetValue(key, out var remembered))
        {
            // The record was dropped when its window was replaced, before anyone had reported the failure.
            _eventFailures[key] = remembered = new(failure, _bulkWindowIsReplay) { Blocks = false };
        }

        remembered.MarkTaken();
    }

    /// <summary>
    /// Writes a change of a named event directly, never through the queue.
    /// </summary>
    /// <param name="sinkEvent">The event the write belongs to.</param>
    /// <param name="key">The key of the instance.</param>
    /// <param name="changeset">The changeset to write.</param>
    /// <param name="eventSequenceNumber">The sequence number of the event.</param>
    /// <param name="mode">How the write is made.</param>
    /// <returns>The outcome of the write.</returns>
    /// <remarks>
    /// Inside a window a rejection becomes a failed partition, reported with those of the queue. Outside one it is thrown, as always.
    /// </remarks>
    async Task<SinkWriteResult> WriteImmediatelyFor(
        QueuedEvent sinkEvent,
        Key key,
        IChangeset<AppendedEvent, ExpandoObject> changeset,
        EventSequenceNumber eventSequenceNumber,
        SinkWriteMode mode)
    {
        var startedInWindow = _isBulkMode;
        var captured = new StrongBox<SinkTimeMode>();
        try
        {
            return await ApplyChangesCore(key, changeset, eventSequenceNumber, mode, sinkEvent.Settled, captured, sinkEvent);
        }
        catch (MongoWriteException exception) when (startedInWindow && exception.WriteError is not null && exception.WriteConcernError is null)
        {
            EvictBulkState(key, captured.Value ?? CurrentMode);
            var error = exception.WriteError;
            return SinkWriteResult.Applied([new FailedPartition(sinkEvent.Partition, sinkEvent.Position) { Owner = sinkEvent.Owner, Reason = $"MongoDB write error {error.Code} ({error.Category}): {error.Message}" }]);
        }
    }

    /// <summary>
    /// Waits for what is queued or being written before a direct write, and stops the write if its event was refused.
    /// </summary>
    /// <param name="sinkEvent">The event the write belongs to; null for a writer that does not name its events.</param>
    /// <param name="writesDirectly">Whether the write goes to MongoDB straight away.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="SinkWriteRefused">A rejected write refused the event.</exception>
    /// <remarks>
    /// A direct write cannot be taken back, so nothing that could still refuse its event may be unfinished. A writer without an
    /// event waits only in a window that stopped queueing, where its write would otherwise overtake what is still queued.
    /// </remarks>
    async Task SettleBeforeDirectWrite(QueuedEvent? sinkEvent, bool writesDirectly)
    {
        lock (_bulkLock)
        {
            ThrowIfRefused(sinkEvent);
            var mustSettle = sinkEvent is null ? !_isBulkMode && _bulkWindowId is not null : writesDirectly;
            if (!mustSettle || !HasUnfinishedWrites) return;
        }

        var drain = await DrainBulk();
        if (sinkEvent is null) return;
        lock (_bulkLock)
        {
            // Failures of another projection stay in the ledger: this one could not retry them.
            sinkEvent.Settled.UnionWith(drain.Batches);
            ThrowIfRefused(sinkEvent);
        }
    }

    /// <summary>
    /// Stops a write whose event was refused. Call it under <see cref="_bulkLock"/>.
    /// </summary>
    /// <param name="sinkEvent">The event the write belongs to, if it is named.</param>
    /// <exception cref="SinkWriteRefused">A rejected write refused the event.</exception>
    static void ThrowIfRefused(QueuedEvent? sinkEvent)
    {
        if (sinkEvent?.IsDropped == true) throw new SinkWriteRefused(sinkEvent.Partition, sinkEvent.Position);
    }

    /// <summary>
    /// Remembers that an event queued a write for an instance. Call it under <see cref="_bulkLock"/>.
    /// </summary>
    /// <param name="sinkEvent">The event the write belongs to, if it is named.</param>
    /// <param name="key">The key of the instance.</param>
    /// <param name="timeMode">How the container holds times of day.</param>
    static void TrackQueuedDocument(QueuedEvent? sinkEvent, Key key, SinkTimeMode timeMode)
    {
        if (sinkEvent?.SharesDocuments == true) sinkEvent.Documents.Add(SinkCacheKey.For(timeMode.Converter.ToBsonValue(key)));
    }

    /// <summary>
    /// Remembers that the open events may have been computed from an instance.
    /// </summary>
    /// <param name="cacheKey">The cache key of the instance.</param>
    /// <remarks>
    /// A read does not say which event it is for. Events that share documents are handled one at a time, so there is one to add it to.
    /// </remarks>
    void TrackDocumentRead(string cacheKey)
    {
        lock (_bulkLock)
        {
            foreach (var sinkEvent in _openEvents)
            {
                if (sinkEvent.SharesDocuments) sinkEvent.Documents.Add(cacheKey);
            }
        }
    }

    /// <summary>
    /// Remembers that the open events looked for instances by content, so the answer can come from any unfinished write.
    /// </summary>
    void TrackContentSearch()
    {
        lock (_bulkLock)
        {
            if (!HasUnfinishedWrites) return;
            foreach (var sinkEvent in _openEvents)
            {
                sinkEvent.SearchedByContent = true;
            }
        }
    }

    void ForgetRetriedFailure(QueuedEvent sinkEvent, EventFailure retried)
    {
        lock (_bulkLock)
        {
            // Another rejection during the wait refused the retry too, so the partition still has to start from there.
            if (!sinkEvent.IsDropped && _eventFailures.TryGetValue(sinkEvent.FailureKey, out var current) && ReferenceEquals(current, retried))
            {
                _eventFailures.Remove(sinkEvent.FailureKey);
                if (_bulkWindowIsReplay && !current.IsFromReplay && (!current.HasBeenTaken || current.IsWaitingToBeTaken))
                {
                    _failuresCoveredByReplay[sinkEvent.FailureKey] = current.Partition;
                }

                // The retry covers these. Reported later, they would make the observer handle the same events once more.
                DropUnreportedFailures(sinkEvent, sinkEvent.Position);
            }
        }
    }

    FailedPartition? CloseEvent(QueuedEvent sinkEvent, bool isReported)
    {
        lock (_bulkLock)
        {
            if (!_openEvents.Contains(sinkEvent)) return null;

            try
            {
                _eventFailures.TryGetValue(sinkEvent.FailureKey, out var remembered);
                if (!isReported)
                {
                    // A refused event with no operation has no batch outcome to drain.
                    if (sinkEvent.IsDropped && remembered is { HasBeenTaken: false }) remembered.LeaveUntaken();
                    return null;
                }

                var failures = TakeBulkFailures(_unreportedBulkOutcomes.Keys, ending: sinkEvent);
                if (sinkEvent.Refusal is { } refusal)
                {
                    failures.Add(failures.Count == 0 && remembered is { HasBeenTaken: true }
                        ? refusal with { IsRefusalOnly = true }
                        : refusal);
                }
                if (failures.Count == 0) return null;

                var earliest = EarliestFailure(failures);
                DropUnreportedFailures(sinkEvent, earliest.EventSequenceNumber);
                RememberTaken(earliest);
                return earliest;
            }
            finally
            {
                _openEvents.Remove(sinkEvent);
            }
        }
    }

    /// <summary>
    /// Drops the failures an event claims or supersedes by retrying. Call it under <see cref="_bulkLock"/>.
    /// </summary>
    /// <param name="sinkEvent">The event whose partition is reported or retried.</param>
    /// <param name="from">The position the partition is handled again from.</param>
    void DropUnreportedFailures(QueuedEvent sinkEvent, EventSequenceNumber from)
    {
        foreach (var (batch, outcome) in _unreportedBulkOutcomes.ToArray())
        {
            var kept = outcome.Failures.Where(failure => failure.Owner != sinkEvent.Owner || failure.EventSourceId != sinkEvent.Partition || failure.EventSequenceNumber.Value < from.Value).ToArray();
            if (kept.Length == 0 && outcome.Error is null) _unreportedBulkOutcomes.Remove(batch);
            else if (kept.Length < outcome.Failures.Length) _unreportedBulkOutcomes[batch] = outcome with { Failures = kept };
        }

        // Rejection takes place before the batch finishes resending independent writes.
        foreach (var batch in _inFlight)
        {
            if (batch.FailedPartitions.ContainsKey((sinkEvent.Owner, sinkEvent.Partition)) ||
                batch.RefusedEvents.Any(failure => failure.Owner == sinkEvent.Owner && failure.EventSourceId == sinkEvent.Partition))
            {
                batch.ClaimedFailures[sinkEvent.FailureKey] = from;
            }
        }
    }

    /// <summary>
    /// Selects the sole reporter of a named failure. Call it under <see cref="_bulkLock"/>.
    /// </summary>
    /// <param name="failure">The failure to take.</param>
    /// <param name="owner">The projection draining the sink, or null for every projection.</param>
    /// <param name="includeOpen">Whether this is the shutdown drain.</param>
    /// <param name="ending">The event taking its own partition's failures, if any.</param>
    /// <returns>Whether this caller can report the failure.</returns>
    bool MayTakeFailure(FailedPartition failure, ProjectionId? owner, bool includeOpen, QueuedEvent? ending)
    {
        if (ending is not null) return failure.Owner == ending.Owner && failure.EventSourceId == ending.Partition;
        if (failure.Owner is not { } projection) return true;
        return (owner is null || owner == projection) &&
            (includeOpen || !_openEvents.Any(sinkEvent => sinkEvent.Owner == projection && sinkEvent.Partition == failure.EventSourceId));
    }

    void TakeReturnedFailures(List<FailedPartition> taken, ProjectionId? owner, bool includeOpen, QueuedEvent? ending)
    {
        foreach (var failure in _eventFailures.Values)
        {
            if (MayTakeFailure(failure.Partition, owner, includeOpen, ending) && failure.TakeReturned()) taken.Add(failure.Partition);
        }
    }

    /// <summary>
    /// The instance, partition and retry position of a queued operation, with the event it belongs to.
    /// </summary>
    /// <param name="ReadModelKey">The key of the instance the operation writes.</param>
    /// <param name="EventSourceId">The partition the operation is reported under if it fails.</param>
    /// <param name="RetryStart">The first event to retry if the operation fails.</param>
    /// <param name="Event">The event the operation belongs to; null for a writer that does not name its events.</param>
    readonly record struct BulkOperationMetadata(Key ReadModelKey, Key EventSourceId, EventSequenceNumber RetryStart, QueuedEvent? Event = null);

    /// <summary>
    /// An event whose writes can be queued. Everything that changes is guarded by <see cref="_bulkLock"/>.
    /// </summary>
    /// <param name="sink">The sink the event writes to.</param>
    /// <param name="owner">The projection handling the event.</param>
    /// <param name="partition">The partition the event was delivered for.</param>
    /// <param name="position">The sequence number of the event.</param>
    /// <param name="sharesDocuments">Whether several partitions of the projection can write the same instance.</param>
    sealed class QueuedEvent(Sink sink, ProjectionId owner, Key partition, EventSequenceNumber position, bool sharesDocuments) : SinkEvent(partition, position)
    {
        /// <summary>
        /// Gets the projection handling the event.
        /// </summary>
        public ProjectionId Owner { get; } = owner;

        /// <summary>
        /// Gets whether several partitions of the projection can write the same instance.
        /// </summary>
        public bool SharesDocuments { get; } = sharesDocuments;

        /// <summary>
        /// Gets what identifies the failure of the event's partition.
        /// </summary>
        public (ProjectionId Owner, Key Partition) FailureKey => (Owner, Partition);

        /// <summary>
        /// Gets the instances the event has read or queued a write for, by cache key. Only kept when it shares documents.
        /// </summary>
        public HashSet<string> Documents { get; } = [];

        /// <summary>
        /// Gets the batches the event has waited for, whose failures its next write reports.
        /// </summary>
        public HashSet<BulkBatch> Settled { get; } = [];

        /// <summary>
        /// Gets or sets whether the event looked for instances by their content while writes were unfinished, so it may depend on any of them.
        /// </summary>
        public bool SearchedByContent { get; set; }

        /// <summary>
        /// Gets or sets the failure its partition has to be handled again from; null while the event stands.
        /// </summary>
        public FailedPartition? Refusal { get; set; }

        /// <summary>
        /// Gets whether nothing more of the event may be written.
        /// </summary>
        public bool IsDropped => Refusal is not null;

        /// <inheritdoc/>
        public override bool IsRefused
        {
            get
            {
                lock (sink._bulkLock) return IsDropped;
            }
        }

        /// <inheritdoc/>
        public override FailedPartition? End() => sink.CloseEvent(this, isReported: true);

        /// <inheritdoc/>
        public override void Dispose() => sink.CloseEvent(this, isReported: false);
    }

    /// <summary>
    /// Where one partition of one projection has to be handled again from. Guarded by <see cref="_bulkLock"/>.
    /// </summary>
    /// <param name="partition">The earliest failure of the partition.</param>
    /// <param name="isFromReplay">Whether the write that failed belonged to a replay.</param>
    sealed class EventFailure(FailedPartition partition, bool isFromReplay)
    {
        bool _isWaitingToBeTaken;
        long _takenAt;

        /// <summary>
        /// Gets or sets the earliest failure of the partition.
        /// </summary>
        public FailedPartition Partition { get; set; } = partition;

        /// <summary>
        /// Gets or sets whether later events of the partition are refused until the failed one is handled again.
        /// </summary>
        public bool Blocks { get; set; } = true;

        /// <summary>
        /// Gets whether the write that failed belonged to a replay.
        /// </summary>
        public bool IsFromReplay { get; } = isFromReplay;

        /// <summary>
        /// Gets whether a failure was returned and has not been handed out again yet.
        /// </summary>
        public bool IsWaitingToBeTaken => _isWaitingToBeTaken;

        /// <summary>Gets whether a reporter has already taken the failure.</summary>
        public bool HasBeenTaken { get; private set; }

        /// <summary>
        /// Remembers that a reporter has taken the failure.
        /// </summary>
        public void MarkTaken()
        {
            HasBeenTaken = true;
            _takenAt = Stopwatch.GetTimestamp();
        }

        /// <summary>
        /// Checks whether a reporter still holds the failure and may return it.
        /// </summary>
        /// <param name="timeout">How long a reporter can hold it.</param>
        /// <returns>True if the failure can still be returned.</returns>
        public bool CanBeReturned(TimeSpan timeout) => HasBeenTaken && Stopwatch.GetElapsedTime(_takenAt) < timeout;

        /// <summary>Leaves the failure for a later drain when its event is disposed without ending.</summary>
        public void LeaveUntaken() => _isWaitingToBeTaken = true;

        /// <summary>
        /// Keeps the failure to hand it out on a later report. Its observer has not recorded it, so later events of the partition are refused.
        /// </summary>
        public void Return()
        {
            Blocks = true;
            _isWaitingToBeTaken = true;
        }

        /// <summary>
        /// Takes the returned failure.
        /// </summary>
        /// <returns>True if the failure was waiting to be handed out again.</returns>
        public bool TakeReturned()
        {
            if (!_isWaitingToBeTaken) return false;
            _isWaitingToBeTaken = false;
            return true;
        }
    }
}
