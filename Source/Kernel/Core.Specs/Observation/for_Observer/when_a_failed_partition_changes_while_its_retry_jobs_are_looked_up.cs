// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer;

[PerFactSpecificationLifecycle]
public class when_a_failed_partition_changes_while_its_retry_jobs_are_looked_up : given.an_observer_with_subscription_for_specific_event_type
{
    const string Partition = "changing-partition";
    readonly JobId _catchUp = JobId.New();
    Func<Task>? _duringLookup;

    void Establish()
    {
        _failedPartitionsState.RegisterAttempt((Key)Partition, 0UL, ["failed"], string.Empty);
        _stateStorage.State = _stateStorage.State with { FailedPartitionCount = 1 };
        _jobsManager.GetJobs(Arg.Any<JobQuery>()).Returns(async _ =>
        {
            var change = _duringLookup;
            _duringLookup = null;
            if (change is not null) await change();
            return (IImmutableList<JobState>)ImmutableList<JobState>.Empty;
        });
    }

    [Fact]
    public async Task should_not_start_the_recovery_until_catch_up_releases_the_partition_it_took()
    {
        _duringLookup = () => _observer.RegisterCatchingUpPartitions(_catchUp, null, [(Key)Partition]);
        await _observer.TryStartRecoverJobForFailedPartition((Key)Partition);
        await ShouldHaveStartedRecoveries(0);

        await _observer.CaughtUp(_catchUp, 1UL, 1UL);
        await _silo.TimerRegistry.FireAllAsync();
        await _silo.TimerRegistry.FireAllAsync();

        await ShouldHaveStartedRecoveries(1);
    }

    [Fact]
    public async Task should_not_start_the_recovery_of_a_failure_that_was_resolved()
    {
        _duringLookup = () => _observer.FailedPartitionRecovered((Key)Partition, 0UL);
        await _observer.TryStartRecoverJobForFailedPartition((Key)Partition);

        await ShouldHaveStartedRecoveries(0);
    }

    [Fact]
    public async Task should_not_start_the_recovery_until_a_replay_of_the_partition_is_done()
    {
        _duringLookup = () =>
        {
            _stateStorage.State.ReplayingPartitions.Add((Key)Partition);
            return Task.CompletedTask;
        };
        await _observer.TryStartRecoverJobForFailedPartition((Key)Partition);
        await ShouldHaveStartedRecoveries(0);

        _stateStorage.State.ReplayingPartitions.Remove((Key)Partition);
        _failedPartitionsState.TryGet((Key)Partition, out var failure);
        await _observer.ReceiveReminder(Observer.PartitionReminderName(failure!.Id), default);

        await ShouldHaveStartedRecoveries(1);
    }

    Task ShouldHaveStartedRecoveries(int count) => _jobsManager.Received(count)
        .Start<IRetryFailedPartition, RetryFailedPartitionRequest>(Arg.Is<RetryFailedPartitionRequest>(_ => _.Key == (Key)Partition));
}
