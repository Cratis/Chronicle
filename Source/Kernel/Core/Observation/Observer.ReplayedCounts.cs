// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation;

/// <content>
/// Puts back the handled-event counts a partition replay removed when that replay never ran.
/// </content>
public partial class Observer
{
    /// <summary>
    /// The counts each partition replay removed before it started. Activation-local: a restart before the refusal loses
    /// them, which the handled counts tolerate like any other crash between two of their writes.
    /// </summary>
    readonly Dictionary<Key, IReadOnlyDictionary<EventTypeId, EventCount>> _countsRemovedForReplay = [];

    /// <summary>
    /// Drops the counts that are not stored when the whole observer replays: those a partition replay removed and those
    /// pending a flush. The replay counts all of them again, so neither a late refusal nor a flush may add them on top.
    /// </summary>
    /// <param name="keepPending">Whether the pending counts come from the same replay, which does not report them again.</param>
    internal void ForgetCountsNotStored(bool keepPending)
    {
        _countsRemovedForReplay.Clear();
        if (keepPending) return;

        _pendingLivePartitionCounts.Clear();
        _pendingHandledCounts.Clear();
    }

    [LoggerMessage(LogLevel.Warning, "Could not restore the handled-event counts of partition {Partition} after its replay did not run; counts remain pending")]
    static partial void FailedRestoringHandledCounts(ILogger logger, Exception exception, Key partition);

    static Dictionary<EventTypeId, EventCount> TakePending(
        Dictionary<Key, Dictionary<EventTypeId, EventCount>> pendingCounts,
        Key partition,
        HashSet<EventTypeId>? eventTypes)
    {
        if (!pendingCounts.TryGetValue(partition, out var pending)) return [];

        var taken = pending.Where(_ => eventTypes?.Contains(_.Key) != false).ToDictionary();
        foreach (var eventType in taken.Keys)
        {
            pending.Remove(eventType);
        }

        if (pending.Count == 0) pendingCounts.Remove(partition);
        return taken;
    }

    /// <summary>
    /// Moves the partition's counts that are not yet stored to the counts its replay replaces, so a later flush does not
    /// add them on top of what the replay counts.
    /// </summary>
    /// <param name="partition">The partition about to be replayed.</param>
    /// <param name="eventTypes">The event types being replayed, or null for all of them.</param>
    /// <param name="removed">The counts the replay replaces, which the pending ones are added to.</param>
    void TakePendingCountsForReplay(Key partition, HashSet<EventTypeId>? eventTypes, Dictionary<EventTypeId, EventCount> removed)
    {
        // Live counts are in the running totals from the moment they are handled; reported counts first when flushed.
        var live = TakePending(_pendingLivePartitionCounts, partition, eventTypes);
        State = WithSubtractedPartitionHandledEventCounts(State, live);
        RecordedHandlingState();

        foreach (var (eventType, count) in live.Concat(TakePending(_pendingHandledCounts, partition, eventTypes)))
        {
            removed[eventType] = removed.GetValueOrDefault(eventType, EventCount.Zero) + count.Value;
        }
    }

    /// <summary>
    /// Counts the events again that a replay which never ran was about to replace.
    /// </summary>
    /// <param name="partition">The partition whose replay did not run.</param>
    /// <returns>True when there were counts to put back; false when nothing was awaited.</returns>
    /// <remarks>
    /// The counts are added to what is stored, never written over it. A storage failure leaves them pending for the next
    /// flush and does not keep the partition held.
    /// </remarks>
    async Task<bool> RestoreCountsRemovedForReplay(Key partition)
    {
        if (!_countsRemovedForReplay.Remove(partition, out var removed) || removed.Count == 0) return false;

        MergeHandledCounts(partition, removed);
        try
        {
            await FlushPendingHandledCounts();
        }
        catch (Exception exception)
        {
            FailedRestoringHandledCounts(logger, exception, partition);
        }

        return true;
    }
}
