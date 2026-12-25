// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer;

/// <summary>
/// An operator asked to recover a partition that catch-up held, and a replay of the whole observer took over before the
/// catch-up reported. The replay releases the hold when it ends, so it is also what has to start the recovery.
/// </summary>
[PerFactSpecificationLifecycle]
public class when_a_replay_ends_with_a_held_recovery : given.an_observer_with_subscription_for_specific_event_type
{
    const string Partition = "held-partition";
    readonly JobId _catchUp = JobId.New();

    void Establish()
    {
        _failedPartitionsState.RegisterAttempt((Key)Partition, 0UL, ["failed"], string.Empty);
        _stateStorage.State = _stateStorage.State with { FailedPartitionCount = 1 };
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>())
            .Returns(EventSequenceNumber.Unavailable);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_start_the_recovery_when_the_replay_is_cancelled(bool walksAllPartitions)
    {
        await HoldRecoveryAndReplay(walksAllPartitions);
        await _observer.ReplayCancelled(null, JobId.New());
        await FireScheduledTurns();

        await ShouldHaveStartedRecoveries(1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_start_the_recovery_when_the_replay_completes_without_resolving_the_failure(bool walksAllPartitions)
    {
        await HoldRecoveryAndReplay(walksAllPartitions);
        await _observer.Replayed(5UL);
        await FireScheduledTurns();

        await ShouldHaveStartedRecoveries(1);
    }

    [Fact]
    public async Task should_not_start_the_recovery_while_replaying()
    {
        await HoldRecoveryAndReplay(false);
        await _observer.CaughtUp(_catchUp, 1UL, 1UL);
        await FireScheduledTurns();

        await ShouldHaveStartedRecoveries(0);
    }

    async Task HoldRecoveryAndReplay(bool walksAllPartitions)
    {
        await _observer.RegisterCatchingUpPartitions(_catchUp, null, walksAllPartitions ? [] : [(Key)Partition], walksAllPartitions);
        await _observer.TryStartRecoverJobForFailedPartition(Partition);
        _stateStorage.State = _stateStorage.State with { IsReplaying = true };
    }

    async Task FireScheduledTurns()
    {
        await _silo.TimerRegistry.FireAllAsync();
        await _silo.TimerRegistry.FireAllAsync();
    }

    Task ShouldHaveStartedRecoveries(int count) => _jobsManager.Received(count)
        .Start<IRetryFailedPartition, RetryFailedPartitionRequest>(Arg.Is<RetryFailedPartitionRequest>(_ => _.Key == (Key)Partition));
}
