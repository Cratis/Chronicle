// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;

namespace Cratis.Chronicle.Observation.for_Observer;

[PerFactSpecificationLifecycle]
public class when_catch_up_releases_a_partition_with_a_held_recovery : given.an_observer_with_subscription_for_specific_event_type
{
    const string Partition = "held-partition";
    readonly JobId _catchUp = JobId.New();
    FailedPartition _failure;

    void Establish()
    {
        _failure = _failedPartitionsState.RegisterAttempt((Key)Partition, 0UL, ["failed"], string.Empty);
        _stateStorage.State = _stateStorage.State with { FailedPartitionCount = 1 };
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>())
            .Returns(EventSequenceNumber.Unavailable);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_start_the_recovery_an_operator_asked_for(bool walksAllPartitions)
    {
        await HoldPartition(walksAllPartitions);
        await _observer.TryStartRecoverJobForFailedPartition(Partition);
        await ConcludeCatchUp();

        await ShouldHaveStartedRecoveries(1);
    }

    [Fact]
    public async Task should_start_the_recovery_a_retry_reminder_asked_for()
    {
        await HoldPartition();
        await _observer.ReceiveReminder(Observer.PartitionReminderName(_failure.Id), default);
        await ConcludeCatchUp();

        await ShouldHaveStartedRecoveries(1);
    }

    [Fact]
    public async Task should_keep_the_recovery_when_a_new_catch_up_takes_the_partition_first()
    {
        var nextCatchUp = JobId.New();
        await HoldPartition();
        await _observer.TryStartRecoverJobForFailedPartition(Partition);
        await _observer.CaughtUp(_catchUp, 1UL, 1UL);
        await _observer.RegisterCatchingUpPartitions(nextCatchUp, null, [(Key)Partition]);
        await FireScheduledTurns();
        await ShouldHaveStartedRecoveries(0);

        await _observer.CaughtUp(nextCatchUp, 1UL, 1UL);
        await FireScheduledTurns();

        await ShouldHaveStartedRecoveries(1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_drop_the_recovery_when_the_failure_was_resolved_while_it_waited(bool resolvedAfterRelease)
    {
        await HoldPartition();
        await _observer.TryStartRecoverJobForFailedPartition(Partition);
        if (!resolvedAfterRelease) await _observer.FailedPartitionRecovered(Partition, 0UL);
        await _observer.CaughtUp(_catchUp, 1UL, 1UL);
        if (resolvedAfterRelease) await _observer.FailedPartitionRecovered(Partition, 0UL);
        await FireScheduledTurns();

        await ShouldHaveStartedRecoveries(0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_drop_the_recovery_when_the_observer_is_replaying(bool requestedByReminder)
    {
        await HoldPartition();
        if (requestedByReminder)
        {
            await _observer.ReceiveReminder(Observer.PartitionReminderName(_failure.Id), default);
        }
        else
        {
            await _observer.TryStartRecoverJobForFailedPartition(Partition);
        }

        await _observer.CaughtUp(_catchUp, 1UL, 1UL);
        _stateStorage.State = _stateStorage.State with { IsReplaying = true };
        await FireScheduledTurns();

        await ShouldHaveStartedRecoveries(0);
    }

    [Fact]
    public async Task should_drop_the_recovery_when_the_observer_was_unsubscribed_while_it_waited()
    {
        await HoldPartition();
        await _observer.TryStartRecoverJobForFailedPartition(Partition);
        await _observer.CaughtUp(_catchUp, 1UL, 1UL);
        await _observer.Unsubscribe();
        await FireScheduledTurns();

        await ShouldHaveStartedRecoveries(0);
    }

    [Fact]
    public async Task should_start_the_recovery_when_routing_releases_a_hold_whose_job_is_gone()
    {
        await HoldPartition();
        await _observer.TryStartRecoverJobForFailedPartition(Partition);
        await _observer.TransitionTo<Routing>();
        await FireScheduledTurns();

        await ShouldHaveStartedRecoveries(1);
    }

    [Fact]
    public async Task should_not_start_a_recovery_nobody_asked_for()
    {
        await HoldPartition();
        await ConcludeCatchUp();

        await ShouldHaveStartedRecoveries(0);
    }

    Task HoldPartition(bool walksAllPartitions = false) =>
        _observer.RegisterCatchingUpPartitions(_catchUp, null, walksAllPartitions ? [] : [(Key)Partition], walksAllPartitions);

    async Task ConcludeCatchUp()
    {
        await _observer.CaughtUp(_catchUp, 1UL, 1UL);
        await FireScheduledTurns();
    }

    async Task FireScheduledTurns()
    {
        await _silo.TimerRegistry.FireAllAsync();
        await _silo.TimerRegistry.FireAllAsync();
    }

    Task ShouldHaveStartedRecoveries(int count) => _jobsManager.Received(count)
        .Start<IRetryFailedPartition, RetryFailedPartitionRequest>(Arg.Is<RetryFailedPartitionRequest>(_ => _.Key == (Key)Partition));
}
