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

    /// <summary>
    /// The released recoveries an operator asked for that got no job. Their next retry reminder queues them again.
    /// </summary>
    readonly HashSet<FailedPartitionId> _operatorRecoveriesAwaitingReminder = [];

    /// <summary>
    /// Queues the recoveries that catch-up no longer holds back.
    /// </summary>
    internal void QueueRecoveriesReleasedByCatchUp()
    {
        if (_recoveriesHeldByCatchUp.Count == 0) return;

        var released = false;
        foreach (var (id, requestedByOperator) in _recoveriesHeldByCatchUp.ToArray())
        {
            var failure = Failures.Partitions.FirstOrDefault(_ => _.Id == id);
            if (failure is not null && IsHeldByCatchUp(failure.Partition)) continue;

            _recoveriesHeldByCatchUp.Remove(id);
            if (failure is null) continue;

            QueueReleasedRecovery(id, requestedByOperator);
            released = true;
        }

        if (released) SchedulePartitionRecoveryTurn();
    }

    void HoldRecoveryUntilCaughtUp(FailedPartition failure) => _recoveriesHeldByCatchUp.TryAdd(failure.Id, false);

    void MarkHeldRecoveryAsRequestedByOperator(Key partition, FailedPartitionId? failureId)
    {
        if (Failures.TryGet(partition, out var failure) && IsExpectedFailure(failure, failureId) && _recoveriesHeldByCatchUp.ContainsKey(failure.Id))
        {
            _recoveriesHeldByCatchUp[failure.Id] = true;
        }
    }

    void QueueReleasedRecovery(FailedPartitionId id, bool requestedByOperator)
    {
        if (_partitionsAwaitingRecoveryLookup.Add(id))
        {
            _partitionsAwaitingRecovery.Enqueue(id);
            _releasedRecoveriesAwaiting[id] = requestedByOperator;
        }
        else if (requestedByOperator)
        {
            _releasedRecoveriesAwaiting[id] = true;
        }
    }

    /// <summary>
    /// Starts a released recovery an operator asked for, and keeps the request for the next retry reminder if no job came out.
    /// </summary>
    /// <param name="failure">The failure to recover.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// The reminder registered when no job comes out is an automatic retry, which skips a partition that has used up its
    /// attempts. The reminder also backs off, so a start that keeps failing is not retried in a tight loop.
    /// </remarks>
    async Task RecoverReleasedPartitionForOperator(FailedPartition failure)
    {
        var jobStarted = false;
        await TryRecoverFailedPartitionForOperator(failure.Partition, failure.Id, () => jobStarted = true);
        if (jobStarted || CannotRecoverFromReminder() || IsObserverReplaying() || IsPartitionReplaying(failure.Partition) || _recoveriesHeldByCatchUp.ContainsKey(failure.Id)) return;
        if (Failures.Partitions.Any(_ => _.Id == failure.Id)) _operatorRecoveriesAwaitingReminder.Add(failure.Id);
    }

    bool CannotRecoverFromReminder() => IsRetired || _removed || IsQuarantined || !_subscription.IsSubscribed;

    void ForgetHeldRecovery(FailedPartitionId id)
    {
        _recoveriesHeldByCatchUp.Remove(id);
        _releasedRecoveriesAwaiting.Remove(id);
        _operatorRecoveriesAwaitingReminder.Remove(id);
    }
}
