// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <content>
/// What the <see cref="Sink"/> takes back when MongoDB rejects a queued write: every event that may have been computed from it.
/// </content>
public partial class Sink
{
    const string RefusedDependentReason = "An earlier queued write that this event may build on was rejected; the event is handled again";

    static readonly IReadOnlyCollection<int> _noOperations = [];

    /// <summary>
    /// Records operations of a batch as failed, and refuses the events that may depend on them in the same step.
    /// </summary>
    /// <param name="batch">The batch that is being written.</param>
    /// <param name="failed">The indexes of the failed operations.</param>
    /// <param name="unsent">The indexes of the operations after them that can still be written.</param>
    /// <param name="reasons">Why they failed.</param>
    /// <param name="outcomeUnknown">Whether the operations may have been written after all.</param>
    void FailOperations(BulkBatch batch, IReadOnlyCollection<int> failed, IReadOnlyCollection<int> unsent, BulkWriteFailureReasons reasons, bool outcomeUnknown = false)
    {
        lock (_bulkLock)
        {
            AddFailedPartitions(failed, batch.Metadata, batch.FailedPartitions, reasons, outcomeUnknown);
            RefuseDependents(batch, failed, unsent, FailuresOfOperations(batch));
        }
    }

    /// <summary>
    /// Leaves out the operations of refused events.
    /// </summary>
    /// <param name="batch">The batch that is being written.</param>
    /// <param name="indexes">The indexes of the operations to write.</param>
    /// <returns>The indexes that may still be written.</returns>
    List<int> WithoutRefused(BulkBatch batch, List<int> indexes)
    {
        lock (_bulkLock)
        {
            return indexes.FindAll(index => !IsRefused(batch, index));
        }
    }

    static bool IsRefused(BulkBatch batch, int index) => batch.Metadata.TryGetValue(index, out var metadata) && metadata.Event?.IsDropped == true;

    static FailedPartition[] FailuresOfOperations(BulkBatch batch) =>
    [
        .. batch.FailedPartitions.Select(partition => new FailedPartition(partition.Key.Partition, partition.Value.RetryStart)
        {
            Owner = partition.Key.Owner,
            Reason = partition.Value.Reason,
            OutcomeUnknown = partition.Value.OutcomeUnknown
        })
    ];

    /// <summary>
    /// Joins the failures of a batch with those of the events it took back, so each partition is reported once, at its earliest position.
    /// </summary>
    /// <param name="failures">The failures to join.</param>
    /// <returns>One failure for each partition.</returns>
    static FailedPartition[] EarliestOfEachPartition(IEnumerable<FailedPartition> failures) =>
    [
        .. failures
            .GroupBy(failure => (failure.Owner, failure.EventSourceId))
            .Select(EarliestFailure)
    ];

    static FailedPartition EarliestFailure(IEnumerable<FailedPartition> failures)
    {
        var earliest = failures.OrderBy(failure => failure.EventSequenceNumber.Value).ThenBy(failure => failure.IsRefusalOnly).First();
        return earliest with { OutcomeUnknown = failures.Any(failure => failure.OutcomeUnknown) };
    }

    /// <summary>
    /// Refuses the events that may have been computed from rejected operations. Call it under <see cref="_bulkLock"/>.
    /// </summary>
    /// <param name="batch">The batch with the rejected operations.</param>
    /// <param name="failed">The indexes of the rejected operations.</param>
    /// <param name="unsent">The indexes of the operations of the batch that can still be written.</param>
    /// <param name="failures">The failures of the batch, one for each partition.</param>
    /// <remarks>
    /// <para>
    /// Open events come first, as they may have read anything that is queued. Then the unsent operations are followed in the order they
    /// were queued: a refused event passes the rejection on through the instances it read and wrote.
    /// </para>
    /// <para>
    /// A refused event that has ended is reported with this batch; an open one reports itself when it ends. The writes of a page
    /// are not in the queue, so nothing can depend on them. Operations without an event are left alone.
    /// </para>
    /// </remarks>
    void RefuseDependents(BulkBatch batch, IReadOnlyCollection<int> failed, IReadOnlyCollection<int> unsent, IReadOnlyCollection<FailedPartition> failures)
    {
        var position = _inFlight.FindIndex(candidate => ReferenceEquals(candidate, batch));
        if (position < 0) return;

        var rejection = new Rejection();
        foreach (var metadata in failed.Where(batch.Metadata.ContainsKey).Select(index => batch.Metadata[index]))
        {
            SeedRejection(rejection, metadata, batch.TimeMode, failures);
        }

        foreach (var sinkEvent in _openEvents)
        {
            if (!sinkEvent.IsDropped && (sinkEvent.SharesDocuments || rejection.Partitions.Contains(sinkEvent.FailureKey)))
            {
                Refuse(sinkEvent);
            }

            if (sinkEvent.IsDropped) rejection.Include(sinkEvent);
        }

        IEnumerable<(BulkOperationMetadata Metadata, SinkTimeMode TimeMode)> remaining =
        [
            .. unsent.Where(batch.Metadata.ContainsKey).Select(index => (batch.Metadata[index], batch.TimeMode)),
            .. _inFlight.Skip(position + 1).SelectMany(successor => successor.Metadata.OrderBy(entry => entry.Key).Select(entry => (entry.Value, successor.TimeMode))),
            .. _bulkOperationMetadata.OrderBy(entry => entry.Key).Select(entry => (entry.Value, _queuedMode ?? batch.TimeMode))
        ];

        foreach (var (metadata, timeMode) in remaining)
        {
            RefuseUnsent(batch, rejection, metadata, timeMode);
        }

        // Without a named event the outcome of the batch evicts what failed, as it always has.
        if (rejection.Partitions.Count == 0) return;

        foreach (var document in rejection.Evicted)
        {
            EvictBulkState(document);
        }

        _readsMustSettle = true;
    }

    void SeedRejection(Rejection rejection, BulkOperationMetadata metadata, SinkTimeMode timeMode, IReadOnlyCollection<FailedPartition> failures)
    {
        var document = SinkCacheKey.For(timeMode.Converter.ToBsonValue(metadata.ReadModelKey));
        rejection.Documents.Add(document);
        rejection.Evicted.Add(document);
        if (metadata.Event is not { } sinkEvent) return;

        if (failures.FirstOrDefault(candidate => candidate.Owner == sinkEvent.Owner && candidate.EventSourceId == sinkEvent.Partition) is { } failure)
        {
            sinkEvent.Refusal ??= RememberFailure(sinkEvent.FailureKey, failure);
        }

        rejection.Include(sinkEvent);
    }

    void RefuseUnsent(BulkBatch batch, Rejection rejection, BulkOperationMetadata metadata, SinkTimeMode timeMode)
    {
        if (metadata.Event is not { } sinkEvent) return;

        if (!sinkEvent.IsDropped)
        {
            if (!rejection.Reaches(sinkEvent)) return;
            if (Refuse(sinkEvent)) batch.RefusedEvents.Add(sinkEvent.Refusal!);
        }

        rejection.Include(sinkEvent);
        rejection.Evicted.Add(SinkCacheKey.For(timeMode.Converter.ToBsonValue(metadata.ReadModelKey)));
    }

    /// <summary>
    /// Refuses an event, from the position its partition has to be handled again from.
    /// </summary>
    /// <param name="sinkEvent">The event to refuse.</param>
    /// <returns>True if its partition had not failed at or before the event yet.</returns>
    bool Refuse(QueuedEvent sinkEvent)
    {
        var failure = new FailedPartition(sinkEvent.Partition, sinkEvent.Position) { Owner = sinkEvent.Owner, Reason = RefusedDependentReason, IsRefusalOnly = true };
        var remembered = RememberFailure(sinkEvent.FailureKey, failure);
        sinkEvent.Refusal = remembered;
        return ReferenceEquals(remembered, failure);
    }

    /// <summary>
    /// Remembers where a partition has to be handled again from.
    /// </summary>
    /// <param name="key">The projection and partition.</param>
    /// <param name="failure">The failure.</param>
    /// <returns>The earliest failure of the partition.</returns>
    FailedPartition RememberFailure((ProjectionId Owner, Key Partition) key, FailedPartition failure)
    {
        // A record that no longer blocks and is not waiting to be handed out has been dealt with. It must not hide this failure.
        if (_eventFailures.TryGetValue(key, out var known) && (known.Blocks || known.IsWaitingToBeTaken) &&
            known.Partition.EventSequenceNumber.Value <= failure.EventSequenceNumber.Value)
        {
            known.Blocks = true;
            known.Partition = EarliestFailure([known.Partition, failure]);
            return known.Partition;
        }

        _eventFailures[key] = new(failure, _bulkWindowIsReplay);
        return failure;
    }

    /// <summary>
    /// How far a rejection reaches: the partitions and instances whose cached state can no longer be trusted.
    /// </summary>
    sealed class Rejection
    {
        /// <summary>
        /// Gets the partitions with a refused event.
        /// </summary>
        public HashSet<(ProjectionId Owner, Key Partition)> Partitions { get; } = [];

        /// <summary>
        /// Gets the instances, by cache key, that a refused event read or wrote.
        /// </summary>
        public HashSet<string> Documents { get; } = [];

        /// <summary>
        /// Gets the instances, by cache key, whose cached state holds a change that is not going to be written.
        /// </summary>
        public HashSet<string> Evicted { get; } = [];

        /// <summary>
        /// Adds a refused event.
        /// </summary>
        /// <param name="sinkEvent">The event.</param>
        public void Include(QueuedEvent sinkEvent)
        {
            Partitions.Add(sinkEvent.FailureKey);
            Documents.UnionWith(sinkEvent.Documents);
        }

        /// <summary>
        /// Checks whether an event can have been computed from what was rejected.
        /// </summary>
        /// <param name="sinkEvent">The event.</param>
        /// <returns>True if it has to be handled again.</returns>
        public bool Reaches(QueuedEvent sinkEvent) =>
            Partitions.Contains(sinkEvent.FailureKey) ||
            (sinkEvent.SharesDocuments && (sinkEvent.SearchedByContent || sinkEvent.Documents.Overlaps(Documents)));
    }
}
