// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_the_watchdog_can_read_a_previously_unreadable_job_state : given.an_observer_with_an_ownerless_partition_replay
{
    static readonly JobId _jobId = JobId.New();
    bool _heldWhileUnreadable;

    protected override IEnumerable<JobState> StoredJobs => [DispatchedReplayJob(_jobId)];

    void Establish() => _jobStorage.Read<JobStateWithLastHandledEvent>(_jobId).Returns(Task.FromResult<Catch<JobStateWithLastHandledEvent, Cratis.Choreography.Storage.Jobs.JobError>>(new InvalidOperationException("Unreadable")));

    async Task Because()
    {
        await RouteAndRepair();
        await _observer.RunWatchdogAsync();
        _heldWhileUnreadable = _stateStorage.State.ReplayingPartitions.Contains(_partition) && !Failed.Any();

        GivenRecordedState(_jobId, 47UL);
        await _observer.RunWatchdogAsync();
    }

    [Fact] void should_keep_the_hold_without_a_failure_while_it_is_unreadable() => _heldWhileUnreadable.ShouldBeTrue();
    [Fact] void should_no_longer_be_replaying_the_partition() => _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
    [Fact] void should_retry_after_the_read_model_position() => Failed.Single().LastAttempt.SequenceNumber.ShouldEqual((EventSequenceNumber)46UL);
}
