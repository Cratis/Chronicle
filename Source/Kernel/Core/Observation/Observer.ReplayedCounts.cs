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

    [LoggerMessage(LogLevel.Warning, "Could not restore the handled-event counts of partition {Partition} after its replay did not run; counts remain pending")]
    static partial void FailedRestoringHandledCounts(ILogger logger, Exception exception, Key partition);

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
