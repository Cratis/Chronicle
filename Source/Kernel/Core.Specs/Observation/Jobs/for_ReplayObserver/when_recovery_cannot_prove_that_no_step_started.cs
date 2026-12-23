// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver;

public class when_recovery_cannot_prove_that_no_step_started : given.a_recovering_replay_with_a_step_plan
{
    [Theory]
    [InlineData(MissingProof.MissingStep)]
    [InlineData(MissingProof.ExtraStep)]
    [InlineData(MissingProof.DuplicateStep)]
    [InlineData(MissingProof.EmptyPlan)]
    [InlineData(MissingProof.ScheduledStep)]
    [InlineData(MissingProof.PreviouslyScheduledStep)]
    [InlineData(MissingProof.PreviouslyRunningJob)]
    public async Task should_resume_the_existing_job_without_failing_it(MissingProof missingProof)
    {
        switch (missingProof)
        {
            case MissingProof.MissingStep:
                StoreSteps();
                break;
            case MissingProof.ExtraStep:
                StoreSteps(_preparedStep, new() { Id = new(_jobId, JobStepId.New()), IsPrepared = true });
                break;
            case MissingProof.DuplicateStep:
                StoreSteps(_preparedStep, _preparedStep);
                break;
            case MissingProof.EmptyPlan:
                _stateStorage.State.StepPlan = [];
                StoreSteps();
                break;
            case MissingProof.ScheduledStep:
                _preparedStep.Status = JobStepStatus.Scheduled;
                break;
            case MissingProof.PreviouslyScheduledStep:
                _preparedStep.StatusChanges.Add(new() { Status = JobStepStatus.Scheduled });
                break;
            case MissingProof.PreviouslyRunningJob:
                _stateStorage.State.StatusChanges.Add(new() { Status = JobStatus.Running });
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(missingProof), missingProof, null);
        }

        await _job.ResumeForTesting();

        _stateStorage.State.Status.ShouldEqual(JobStatus.StartingSteps);
        await _replayServiceClient.Received(1).ResumeReplayFor(Arg.Is<ObserverDetails>(details => details.ReplayJobId == _jobId.Value));
        await _replayServiceClient.DidNotReceive().BeginReplayFor(Arg.Any<ObserverDetails>());
    }

    public enum MissingProof
    {
        MissingStep = 0,
        ExtraStep = 1,
        DuplicateStep = 2,
        EmptyPlan = 3,
        ScheduledStep = 4,
        PreviouslyScheduledStep = 5,
        PreviouslyRunningJob = 6
    }
}
