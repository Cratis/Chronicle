// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;
using Cratis.Monads;
using JobError = Cratis.Choreography.Storage.Jobs.JobError;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost.given;

public class an_existing_catch_up_that_started_before_the_cursor : for_Observer.given.an_observer_with_subscription_for_specific_event_type
{
    protected static readonly Key _partition = "waiting-partition";
    protected static readonly EventSequenceNumber _from = 20UL;
    readonly JobId _existingJob = JobId.New();
    JobState _job;

    protected async Task CatchUpWithExistingJob(JobStatus status)
    {
        _stateStorage.State = _stateStorage.State with { LastHandledEventSequenceNumber = 100UL, NextEventSequenceNumber = 101UL };
        _job = new JobState
        {
            Id = _existingJob,
            Status = status,
            Request = new CatchUpObserverRequest(_observerKey, _definitionStorage.State.Type, _from, [event_type])
        };
        HasOutstandingJobs(_job);
        _jobsManager.Resume(_existingJob).Returns(true);
        _jobStepStorage.GetForJob(_existingJob, Arg.Any<JobStepStatus[]>()).Returns(
            Catch<IImmutableList<JobStepState>>.Success(ImmutableList.Create<JobStepState>(new HandleEventsForPartitionState { Partition = _partition })));
        await _observer.CatchUp();
        await _observer.RegisterCatchingUpPartitions(_existingJob, null, [_partition]);
    }

    protected async Task LoseTheCatchUpAndRestart()
    {
        HasOutstandingJobs();
        _jobStorage.GetJob(_existingJob).Returns(Catch<JobState, JobError>.FromError(JobError.NotFound));
        await Restart();
    }

    protected Task RestartWhileTheCatchUpRuns()
    {
        _jobStorage.GetJob(_existingJob).Returns(Catch<JobState, JobError>.Success(_job));
        _jobsManager.ClearReceivedCalls();
        return Restart();
    }

    async Task Restart()
    {
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(_from, Arg.Any<IEnumerable<EventType>>(), (EventSourceId)_partition).Returns(_from);
        _jobsManager.Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Any<CatchUpObserverPartitionRequest>())
            .Returns(Result<JobId, StartJobError>.Success(JobId.New()));
        await Crash();
        _observer.SetSubscription(subscription);
        await _observer.TransitionTo<Routing>();
        await _silo.TimerRegistry.FireAllAsync();
    }
}
