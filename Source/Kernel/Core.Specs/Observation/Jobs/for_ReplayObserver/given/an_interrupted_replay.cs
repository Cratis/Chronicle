// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Monads;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.given;

public class an_interrupted_replay : a_replay_observer_job
{
    protected readonly IHandleEventsForObserver _step = Substitute.For<IHandleEventsForObserver>();
    protected IImmutableList<JobStepState> _storedSteps;

    protected ObserverDetails ReplayDetails => new(_request.ObserverKey, _request.ObserverType) { ReplayJobId = _jobId.Value };

    protected override void ConfigureSilo()
    {
        var jobsStorage = Substitute.For<IJobsStorage>();
        jobsStorage.GetFor("event-store", "namespace").Returns(new JobsStorage(_jobStorage, _jobStepStorage));
        _silo.AddService(jobsStorage);
    }

    protected async Task ArrangeInterruptedReplay(JobStatus status)
    {
        _observer.GetFailedPartitionKeys().Returns([]);
        var steps = await _job.PrepareStepsForTesting(_request);
        _stateStorage.State.Request = _request;
        _stateStorage.State.Status = status;
        _stateStorage.State.Progress.TotalSteps = steps.Count;
        _stateStorage.State.StepPlan = steps.Select(step => new PlannedJobStep(
            step.Id, step.Type, step.Stage, step.Request.GetType().AssemblyQualifiedName!, JsonSerializer.Serialize(step.Request))).ToList();
        _storedSteps = steps.Select(step => new JobStepState
        {
            Id = new(step.Key.JobId, step.Id),
            Type = step.Type,
            Stage = step.Stage,
            IsPrepared = true,
            Status = JobStepStatus.Unknown
        }).ToImmutableList();
        _jobStepStorage.GetForJob(Arg.Any<JobId>(), Arg.Any<JobStepStatus[]>())
            .Returns(_ => Task.FromResult(Catch<IImmutableList<JobStepState>>.Success(_storedSteps)));
        _observer.IsSubscribed().Returns(true);
        _observer.GetState().Returns(ObserverState.Empty with { RunningState = ObserverRunningState.Replaying });
        _silo.AddProbe<IHandleEventsForObserver>(_ => _step);
        _step.Start(Arg.Any<GrainId>()).Returns(Task.FromResult(Result<StartJobStepError>.Success()));
    }
}
