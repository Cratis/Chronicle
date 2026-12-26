// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation;

/// <content>
/// Keeps the partition replays that were asked for while other work held the partition.
/// </content>
public partial class Observer
{
    /// <summary>
    /// Activation-local pending partition replays. Partition replay requests and their release callbacks are non-interleaving grain calls.
    /// </summary>
    readonly Dictionary<Key, List<PendingPartitionReplay>> _pendingPartitionReplays = [];

    bool HasQueuedPartitionReplays => _pendingPartitionReplays.Count > 0;

    bool HasQueuedPartitionReplay(Key partition) => _pendingPartitionReplays.ContainsKey(partition);

    Key[] PartitionsWithQueuedReplay() => _pendingPartitionReplays.Keys.ToArray();

    void ForgetQueuedPartitionReplays() => _pendingPartitionReplays.Clear();

    void QueuePartitionReplay(Key partition, PendingPartitionReplay request)
    {
        if (!_pendingPartitionReplays.TryGetValue(partition, out var pending))
        {
            pending = [];
            _pendingPartitionReplays.Add(partition, pending);
        }

        // Coalesce equivalent work; a bounded or selected-type replay must not absorb a full repair.
        if (!pending.Exists(_ => _.Through == request.Through && _.RetainOtherCounts == request.RetainOtherCounts && _.EventTypes.SequenceEqual(request.EventTypes)))
        {
            pending.Add(request);
        }
    }

    bool TryTakeQueuedPartitionReplay(Key partition, [NotNullWhen(true)] out PendingPartitionReplay? next)
    {
        next = null;
        if (!_pendingPartitionReplays.TryGetValue(partition, out var pending)) return false;

        next = pending[0];
        pending.RemoveAt(0);
        if (pending.Count == 0)
        {
            _pendingPartitionReplays.Remove(partition);
        }

        return true;
    }

    sealed record PendingPartitionReplay(EventSequenceNumber Through, EventType[] EventTypes, bool RetainOtherCounts);
}
