// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_a_partition_replay_completes_after_its_start_answer_was_lost_and_an_earlier_replay_died : given.an_observer_with_subscription_for_specific_event_type
{
    static readonly Key _partition = "A";
    static readonly JobId _deadJob = JobId.New();
    static readonly JobId _currentJob = JobId.New();
    ReplayObserverPartitionRequest _deadRequest;
    ReplayObserverPartitionRequest _currentRequest;
    bool _heldAfterRepair;
    bool _heldAfterLateReport;

    void Establish()
    {
        _stateStorage.State = _stateStorage.State with { LastHandledEventSequenceNumber = 44UL, NextEventSequenceNumber = 45UL };
        _jobsManager.Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(Arg.Any<ReplayObserverPartitionRequest>())
            .Returns(
                call =>
                {
                    _deadRequest = call.Arg<ReplayObserverPartitionRequest>();
                    return Task.FromResult(Result<JobId, StartJobError>.Success(_deadJob));
                },
                call =>
                {
                    _currentRequest = call.Arg<ReplayObserverPartitionRequest>();
                    return Task.FromException<Result<JobId, StartJobError>>(new TimeoutException());
                });
    }

    async Task Because()
    {
        await _observer.ReplayPartition(_partition);
        HasOutstandingJobs(new JobState { Id = _deadJob, Status = JobStatus.Failed, Request = _deadRequest });
        await _observer.TransitionTo<Routing>();
        await _silo.TimerRegistry.FireAllAsync();
        _heldAfterRepair = _stateStorage.State.ReplayingPartitions.Contains(_partition);

        await Cratis.Specifications.Catch.Exception(() => _observer.ReplayPartition(_partition));
        HasOutstandingJobs(new JobState { Id = _currentJob, Status = JobStatus.Running, Request = _currentRequest });
        await _observer.PartitionReplayed(_partition, 44UL, 44UL, [], _deadRequest.OwnershipEpoch, _deadJob);
        _heldAfterLateReport = _stateStorage.State.ReplayingPartitions.Contains(_partition);

        await _observer.PartitionReplayed(_partition, 44UL, 44UL, [], _currentRequest.OwnershipEpoch, _currentJob);
    }

    [Fact] void should_release_the_hold_of_the_replay_that_died() => _heldAfterRepair.ShouldBeFalse();
    [Fact] void should_ignore_a_late_report_from_the_replay_that_died() => _heldAfterLateReport.ShouldBeTrue();
    [Fact] void should_release_the_partition_when_the_current_replay_completes() => _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
}
