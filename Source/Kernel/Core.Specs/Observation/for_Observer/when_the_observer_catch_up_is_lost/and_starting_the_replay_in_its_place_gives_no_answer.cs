// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Diagnostics.Load;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost;

public class and_starting_the_replay_in_its_place_gives_no_answer : given.a_reducer_partition_waiting_for_the_observer_catch_up
{
    readonly ManualTimeProvider _clock = new();
    bool _lateJobMayRunAtFirst;
    bool _lateJobMayRunWhileStillHeld;
    bool _heldWithoutTheClaimOfTheJob;
    bool _failedWhileAWriteCanBeUnderWay;
    bool _lateJobMayRunInTheEnd;

    public and_starting_the_replay_in_its_place_gives_no_answer() => _timeProvider = _clock;

    void Establish() => _jobsManager.Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(Arg.Any<ReplayObserverPartitionRequest>())
        .Returns(Task.FromException<Result<JobId, StartJobError>>(new TimeoutException()));

    async Task Because()
    {
        await LoseTheCatchUpAndRestart();
        _clock.Advance(TimeSpan.FromMinutes(4));
        await _observer.RunWatchdogAsync();
        _lateJobMayRunAtFirst = await LateJobMayRun();
        _clock.Advance(TimeSpan.FromMinutes(1));
        await _observer.RunWatchdogAsync();
        _lateJobMayRunWhileStillHeld = await LateJobMayRun();
        _clock.Advance(TimeSpan.FromMinutes(4));
        await _observer.RunWatchdogAsync();
        _heldWithoutTheClaimOfTheJob = Stored.ReplayingPartitions.Contains(_waitingPartition);
        _failedWhileAWriteCanBeUnderWay = Failed.Any();
        _clock.Advance(TimeSpan.FromMinutes(1));
        await _observer.RunWatchdogAsync();
        _lateJobMayRunInTheEnd = await LateJobMayRun();
    }

    Task<bool> LateJobMayRun()
    {
        var request = Replays.Single();
        return new ObserverOwnershipEpochRule().MayRun(new(new(JobKey.NotSet, JobId.New(), JobType.NotSet, request), request, _storage), CancellationToken.None);
    }

    [Fact] void should_let_the_job_run_at_first() => _lateJobMayRunAtFirst.ShouldBeTrue();
    [Fact] void should_refuse_the_job_before_the_partition_fails() => _lateJobMayRunWhileStillHeld.ShouldBeFalse();
    [Fact] void should_keep_the_partition_held_while_a_write_of_the_job_can_be_under_way() => _heldWithoutTheClaimOfTheJob.ShouldBeTrue();
    [Fact] void should_not_fail_the_partition_while_a_write_of_the_job_can_be_under_way() => _failedWhileAWriteCanBeUnderWay.ShouldBeFalse();
    [Fact] void should_refuse_the_job_after_the_partition_failed() => _lateJobMayRunInTheEnd.ShouldBeFalse();
    [Fact] void should_not_hold_the_partition_for_ever() => Stored.ReplayingPartitions.ShouldNotContain(_waitingPartition);
    [Fact] void should_fail_the_partition_from_the_first_event() => Failed.Single().EffectiveRetryStart.ShouldEqual(EventSequenceNumber.First);
    [Fact] void should_rebuild_the_read_model_when_it_is_retried() => Failed.Single().ReplayEpoch.ShouldNotBeNull();
}
