// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer;

[PerFactSpecificationLifecycle]
public class when_a_released_operator_recovery_gets_no_job : given.an_exhausted_partition
{
    string _reminder;

    async Task Establish()
    {
        _reminder = Observer.PartitionReminderName(FailedPartition.Id);
        _jobsManager.Start<IRetryFailedPartition, RetryFailedPartitionRequest>(Arg.Any<RetryFailedPartitionRequest>()).Returns(
            Task.FromResult(Result<JobId, StartJobError>.Failed(StartJobError.NoJobStepsToStart)),
            Task.FromResult(Result<JobId, StartJobError>.Success(JobId.New())));
        var catchUp = JobId.New();
        await _observer.RegisterCatchingUpPartitions(catchUp, null, [(Key)Partition]);
        await _observer.TryStartRecoverJobForFailedPartition((Key)Partition);
        await _observer.CaughtUp(catchUp, 50UL, 50UL);
        await FireScheduledTurns();
    }

    [Fact]
    public async Task should_not_try_again_before_the_retry_reminder() => await ShouldHaveTried(1);

    [Fact]
    public async Task should_try_again_for_the_operator_when_the_retry_reminder_arrives()
    {
        await ReceiveReminder();

        await ShouldHaveTried(2);
    }

    [Fact]
    public async Task should_not_try_again_when_the_failure_was_resolved()
    {
        await _observer.FailedPartitionRecovered((Key)Partition, LastFailedSequenceNumber);
        await ReceiveReminder();

        await ShouldHaveTried(1);
    }

    [Fact]
    public async Task should_not_try_again_when_the_observer_was_unsubscribed()
    {
        await _observer.Unsubscribe();
        await ReceiveReminder();

        await ShouldHaveTried(1);
    }

    [Fact]
    public async Task should_not_try_again_when_a_replay_of_the_partition_started()
    {
        _stateStorage.State.ReplayingPartitions.Add((Key)Partition);
        await ReceiveReminder();

        await ShouldHaveTried(1);
    }

    async Task ReceiveReminder()
    {
        await _observer.ReceiveReminder(_reminder, default);
        await FireScheduledTurns();
    }

    async Task FireScheduledTurns()
    {
        await _silo.TimerRegistry.FireAllAsync();
        await _silo.TimerRegistry.FireAllAsync();
    }

    Task ShouldHaveTried(int count) => _jobsManager.Received(count)
        .Start<IRetryFailedPartition, RetryFailedPartitionRequest>(Arg.Is<RetryFailedPartitionRequest>(_ => _.Key == (Key)Partition));
}
