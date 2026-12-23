// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Observation;

/// <content>
/// Recovering every failed partition an observer remembers.
/// </content>
/// <remarks>
/// Recovering a partition starts a job for it through the jobs manager, which reads the observer's jobs from storage
/// and then prepares and starts the job. For an observer that has accumulated hundreds of failed partitions, doing all
/// of them in one go keeps the observer busy for longer than a grain call's response timeout - and while it is busy,
/// nothing else reaches it: not a client's subscribe, not the unsubscribe of the connection it replaces, not a failed
/// partition being reported. A client whose subscribe times out retries it, and every subscribe used to ask for a full
/// recovery of its own on top of those still waiting, so after a reconnect the observer never caught up with the work
/// queued on it and stayed disconnected.
/// <para>
/// So a request to recover is remembered rather than acted on immediately, however many times it is made, and the
/// work is done a bounded batch per turn, letting whatever else is waiting for the observer in between.
/// </para>
/// <para>
/// Each batch also takes the silo's <see cref="ISubscriptionAdmission"/>, the same bound every event store's projection
/// subscriptions share, so a cold start does not run recoveries for thousands of observers at once on top of the
/// subscriptions. A batch never waits for admission inside the turn - that would hold the observer while it queues for
/// the silo - it tries, and when none is free comes back in a later turn. Recoveries only get their share of the
/// admission (<see cref="ISubscriptionAdmission.RecoveryLimit"/>), so however long a batch runs, projection
/// subscriptions still find room. Every subscribe asks for a retry-job sweep, so on a cold start every observer is
/// turned away at once; the delay before trying again is jittered so they do not all come back in the same second.
/// </para>
/// </remarks>
public partial class Observer
{
    /// <summary>
    /// The most failed partitions the observer starts recovering in a single turn.
    /// </summary>
    internal const int MaxPartitionRecoveriesPerTurn = 10;

    /// <summary>
    /// The shortest wait before a recovery batch tries again when the silo's subscription admission is fully taken.
    /// </summary>
    internal static readonly TimeSpan MinRecoveryAdmissionRetryDelay = TimeSpan.FromMilliseconds(500);

    /// <summary>
    /// The longest wait before a recovery batch tries again when the silo's subscription admission is fully taken.
    /// </summary>
    internal static readonly TimeSpan MaxRecoveryAdmissionRetryDelay = TimeSpan.FromMilliseconds(1500);

    static readonly TimeSpan _recoveryStartFailureDelay = TimeSpan.FromSeconds(5);

    readonly Queue<FailedPartitionId> _partitionsAwaitingRecovery = new();
    readonly HashSet<FailedPartitionId> _partitionsAwaitingRecoveryLookup = [];
    bool _recoveryOfAllFailedPartitionsRequested;
    bool _partitionRecoveryTurnScheduled;

    /// <inheritdoc/>
    public async Task TryRecoverAllFailedPartitions()
    {
        if (IsRetired || _removed) return;
        await ThrowIfKeyDoesNotOwnDefinition();

        await ReconcilePartitionDeferrals();
        _recoveryOfAllFailedPartitionsRequested = true;
        _retryJobSweepRequested = true;
        SchedulePartitionRecoveryTurn();
    }

    /// <summary>
    /// Gets the jittered wait before a recovery batch turned away by the silo's admission tries again.
    /// </summary>
    /// <param name="jitter">A value in [0, 1) choosing where between the shortest and the longest wait this one lands.</param>
    /// <returns>The wait.</returns>
    internal static TimeSpan NextRecoveryAdmissionRetryDelay(double jitter) =>
        MinRecoveryAdmissionRetryDelay + ((MaxRecoveryAdmissionRetryDelay - MinRecoveryAdmissionRetryDelay) * Math.Clamp(jitter, 0, 1));

    void SchedulePartitionRecoveryTurn(TimeSpan delay = default)
    {
        if (_partitionRecoveryTurnScheduled)
        {
            return;
        }

        _partitionRecoveryTurnScheduled = true;
        this.ScheduleInSeparateTurn(RecoverNextBatchOfFailedPartitions, delay);
    }

    async Task RecoverNextBatchOfFailedPartitions()
    {
        _partitionRecoveryTurnScheduled = false;
        if (IsRetired || _removed || !CanRecoverFailedPartitions())
        {
            ForgetPartitionsAwaitingRecovery();
            return;
        }

        var admission = ServiceProvider.GetRequiredService<ISubscriptionAdmission>();
        if (!admission.TryEnterForRecovery())
        {
            logger.DeferringRecoveryOfFailedPartitionsForAdmission();
            SchedulePartitionRecoveryTurn(NextRecoveryAdmissionRetryDelay(Random.Shared.NextDouble()));
            return;
        }

        // The sweep and the partition recoveries of this turn share one budget of job drops.
        _retryJobDropBudget = MaxRetryJobDropsPerTurn;
        try
        {
            await RecoverBatchOfFailedPartitions();
        }
        finally
        {
            _retryJobDropBudget = null;
            admission.ReleaseRecovery();
        }
    }

    async Task RecoverBatchOfFailedPartitions()
    {
        if (_recoveryOfAllFailedPartitionsRequested)
        {
            _recoveryOfAllFailedPartitionsRequested = false;
            foreach (var partition in Failures.Partitions.Where(_ => !_.IsQuarantined && _partitionsAwaitingRecoveryLookup.Add(_.Id)))
            {
                _partitionsAwaitingRecovery.Enqueue(partition.Id);
            }
        }

        if (_retryJobSweepRequested)
        {
            _retryJobSweepRequested = await DropRetryJobsThatCanNeverRun();
        }

        var config = await GetRetryConfiguration();
        var started = 0;
        var failedToStart = false;
        var notStarted = new List<FailedPartitionId>();
        while (started < MaxPartitionRecoveriesPerTurn && _partitionsAwaitingRecovery.TryDequeue(out var failedPartitionId))
        {
            _partitionsAwaitingRecoveryLookup.Remove(failedPartitionId);

            // The partition may have recovered, been cleared or been quarantined since it was queued. An operator may
            // retry one that ran out of automatic retries.
            var wasHeldByCatchUp = _releasedRecoveriesAwaiting.Remove(failedPartitionId, out var requestedByOperator);
            if (wasHeldByCatchUp && IsObserverReplaying())
            {
                continue;
            }

            var partition = Failures.Partitions.FirstOrDefault(_ => _.Id == failedPartitionId);
            if (wasHeldByCatchUp && partition is not null && IsPartitionReplaying(partition.Partition))
            {
                // The replay reads the partition again, so the operator's request is dropped. An automatic retry is
                // refused before it starts and backs off until the replay is done.
                requestedByOperator = false;
            }

            if (partition is null || (partition.IsQuarantined && !requestedByOperator))
            {
                continue;
            }

            var attemptCount = partition.AttemptsInCurrentBudget;
            if (!requestedByOperator && config.MaxRetryAttempts > 0 && attemptCount > config.MaxRetryAttempts)
            {
                logger.SkippingRecoveryMaxAttemptsExceeded(partition.Partition, attemptCount, config.MaxRetryAttempts);
                continue;
            }

            if (attemptCount > 0)
            {
                logger.StartingRecoveryWithExistingAttempts(partition.Partition, attemptCount, config.MaxRetryAttempts);
            }

            try
            {
                if (requestedByOperator)
                {
                    await RecoverReleasedPartitionForOperator(partition);
                }
                else
                {
                    await StartRecoverJobForFailedPartition(partition);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !IsRetired)
            {
                // A job that cannot be started - its grain could not activate while the silo was busy - must not end the
                // turn: the partitions still queued would wait for the next subscription, which may never come.
                logger.CouldNotStartRecoveryOfFailedPartition(ex, partition.Partition);
                notStarted.Add(failedPartitionId);
                if (wasHeldByCatchUp) _releasedRecoveriesAwaiting[failedPartitionId] = requestedByOperator;
                failedToStart = true;
            }

            started++;
        }

        // Tried again in a later turn, not in this one: it would only fail the same way again straight away.
        foreach (var failedPartitionId in notStarted.Where(_partitionsAwaitingRecoveryLookup.Add))
        {
            _partitionsAwaitingRecovery.Enqueue(failedPartitionId);
        }

        if (_partitionsAwaitingRecovery.Count > 0 || _retryJobSweepRequested)
        {
            logger.DeferringRecoveryOfFailedPartitions(_partitionsAwaitingRecovery.Count);
            SchedulePartitionRecoveryTurn(failedToStart ? _recoveryStartFailureDelay : TimeSpan.Zero);
        }
    }

    bool CanRecoverFailedPartitions()
    {
        if (IsQuarantined)
        {
            logger.SkippingFailedPartitionRecoveryBecauseObserverIsQuarantined();
            return false;
        }

        // A recovery job prepares against the observer's subscriber. With none, every job fails to prepare and the
        // partitions stay failed - the next subscribe asks for their recovery again.
        if (!_subscription.IsSubscribed)
        {
            logger.SkippingFailedPartitionRecoveryBecauseObserverIsNotSubscribed();
            return false;
        }

        return true;
    }

    void ForgetPartitionsAwaitingRecovery()
    {
        _recoveryOfAllFailedPartitionsRequested = false;
        _retryJobSweepRequested = false;
        _partitionsAwaitingRecovery.Clear();
        _partitionsAwaitingRecoveryLookup.Clear();
        _releasedRecoveriesAwaiting.Clear();
        _operatorRecoveriesAwaitingReminder.Clear();
    }
}
