// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation;

/// <content>
/// Recoveries asked for while catch-up holds the failed partition.
/// </content>
/// <remarks>
/// Catch-up and a recovery must not deliver to the same partition at once, so a recovery cannot start while catch-up
/// holds it. Whoever asked does not ask again: an operator is told the retry was accepted, and a retry reminder is
/// unregistered when it is received. The recovery is therefore remembered and queued as soon as the hold is released.
/// It is remembered in memory only; a new activation recovers every failed partition when it is subscribed.
/// </remarks>
public partial class Observer
{
    /// <summary>
    /// The held recoveries, and whether an operator asked for each. An operator's retry also overrides the automatic attempt limit.
    /// </summary>
    readonly Dictionary<FailedPartitionId, bool> _recoveriesHeldByCatchUp = [];

    /// <summary>
    /// The released recoveries waiting for their turn, and whether an operator asked for each.
    /// </summary>
    readonly Dictionary<FailedPartitionId, bool> _releasedRecoveriesAwaiting = [];

    void HoldRecoveryUntilCaughtUp(FailedPartition failure) => _recoveriesHeldByCatchUp.TryAdd(failure.Id, false);

    void MarkHeldRecoveryAsRequestedByOperator(Key partition)
    {
        if (Failures.TryGet(partition, out var failure) && _recoveriesHeldByCatchUp.ContainsKey(failure.Id))
        {
            _recoveriesHeldByCatchUp[failure.Id] = true;
        }
    }

    void QueueRecoveriesReleasedByCatchUp()
    {
        if (_recoveriesHeldByCatchUp.Count == 0) return;

        var released = false;
        foreach (var (id, requestedByOperator) in _recoveriesHeldByCatchUp.ToArray())
        {
            var failure = Failures.Partitions.FirstOrDefault(_ => _.Id == id);
            if (failure is not null && IsHeldByCatchUp(failure.Partition)) continue;

            _recoveriesHeldByCatchUp.Remove(id);
            if (failure is null) continue;

            if (_partitionsAwaitingRecoveryLookup.Add(id))
            {
                _partitionsAwaitingRecovery.Enqueue(id);
                _releasedRecoveriesAwaiting[id] = requestedByOperator;
            }
            else if (requestedByOperator)
            {
                _releasedRecoveriesAwaiting[id] = true;
            }

            released = true;
        }

        if (released) SchedulePartitionRecoveryTurn();
    }
}
