// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Storage.Sinks;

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
    /// Gets whether something queued or sent has no outcome yet. Read it under <see cref="_bulkLock"/>.
    /// </summary>
    bool HasUnfinishedWrites => _bulkOperations.Count > 0 || _inFlight.Count > 0;

    /// <inheritdoc/>
    /// <remarks>
    /// The event is registered before the wait, so a rejection that happens during the wait refuses it. Nothing is locked while
    /// waiting: an event of another projection goes on writing meanwhile.
    /// </remarks>
    public async ValueTask<SinkEvent?> BeginEvent(ProjectionId owner, Key partition, EventSequenceNumber position, bool sharesDocuments)
    {
        _bulkCancellation.Token.ThrowIfCancellationRequested();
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
                    sinkEvent.Refusal = failure.Partition;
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
            if (mustSettle) await DrainBulk();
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
    /// <remarks>
    /// A failure is handed out again at most once. It is dropped when its partition has been retried since, as that retry started
    /// at or before the failed event.
    /// </remarks>
    public void ReturnFailures(IEnumerable<FailedPartition> failures)
    {
        lock (_bulkLock)
        {
            foreach (var returned in failures)
            {
                foreach (var (key, failure) in _eventFailures)
                {
                    if (key.Partition != returned.EventSourceId || returned.EventSequenceNumber.Value < failure.Partition.EventSequenceNumber.Value)
                    {
                        continue;
                    }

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

    void ForgetRetriedFailure(QueuedEvent sinkEvent, EventFailure retried)
    {
        lock (_bulkLock)
        {
            // Another rejection during the wait refused the retry too, so the partition still has to start from there.
            if (!sinkEvent.IsDropped && _eventFailures.TryGetValue(sinkEvent.FailureKey, out var current) && ReferenceEquals(current, retried))
            {
                _eventFailures.Remove(sinkEvent.FailureKey);
            }
        }
    }

    FailedPartition? CloseEvent(QueuedEvent sinkEvent, bool isReported)
    {
        lock (_bulkLock)
        {
            if (!_openEvents.Remove(sinkEvent) || sinkEvent.Refusal is not { } refusal) return null;
            if (isReported) return refusal;

            // An event that was abandoned is reported by its own position only, so an earlier failure would be lost.
            if (refusal.EventSequenceNumber.Value < sinkEvent.Position.Value && _eventFailures.TryGetValue(sinkEvent.FailureKey, out var failure))
            {
                failure.Return();
            }

            return null;
        }
    }

    /// <summary>
    /// Takes the failures that were returned, so each is handed out once more. Call it under <see cref="_bulkLock"/>.
    /// </summary>
    /// <param name="owner">The projection to take them for; null takes those of every projection.</param>
    /// <returns>The failures.</returns>
    List<FailedPartition> TakeReturnedFailures(ProjectionId? owner)
    {
        var taken = new List<FailedPartition>();
        foreach (var (key, failure) in _eventFailures)
        {
            if ((owner is null || key.Owner == owner) && failure.TakeReturned()) taken.Add(failure.Partition);
        }

        return taken;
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
        public override FailedPartition? End() => sink.CloseEvent(this, isReported: true);

        /// <inheritdoc/>
        public override void Dispose() => sink.CloseEvent(this, isReported: false);
    }

    /// <summary>
    /// Where one partition of one projection has to be handled again from. Guarded by <see cref="_bulkLock"/>.
    /// </summary>
    /// <param name="partition">The earliest failure of the partition.</param>
    sealed class EventFailure(FailedPartition partition)
    {
        bool _wasReturned;
        bool _isWaitingToBeTaken;

        /// <summary>
        /// Gets or sets the earliest failure of the partition.
        /// </summary>
        public FailedPartition Partition { get; set; } = partition;

        /// <summary>
        /// Gets or sets whether later events of the partition are refused until the failed one is handled again.
        /// </summary>
        public bool Blocks { get; set; } = true;

        /// <summary>
        /// Keeps the failure to hand it out again. Only the first return counts, so a failure nobody accepts does not go round for ever.
        /// </summary>
        public void Return()
        {
            if (_wasReturned) return;
            _wasReturned = true;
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
