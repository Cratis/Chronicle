// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Observation;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.for_Observer.when_nudging_stalled_jobs;

public class and_a_running_catch_up_job_made_no_progress_for_the_stall_period : given.a_stalled_job_with_recorded_logs
{
    void Establish()
    {
        _stateStorage.State = _stateStorage.State with { IsReplaying = false, RunningState = ObserverRunningState.Active };
        _stateStorage.State.CatchingUpPartitions.Add("catching-up");
        _job.Progress.SuccessfulSteps = 2;
        _job.Progress.FailedSteps = 1;
        _job.Progress.StoppedSteps = 1;
        _job.Progress.UnreachableSteps = 2;
    }

    async Task Because()
    {
        await _observer.NudgeStalledJobs();
        AdvanceClock();
        await _observer.NudgeStalledJobs();
    }

    [Fact] async Task should_resume_the_job_once() => await _jobsManager.Received(1).ResumeIfRunning(_job.Id);
    [Fact] void should_never_call_the_unconditional_resume() => _jobsManager.DidNotReceive().Resume(Arg.Any<JobId>());
    [Fact] void should_not_route_the_observer() => _stateStorage.State.RunningState.ShouldEqual(ObserverRunningState.Active);

    [Fact] void should_name_the_job_type_and_the_observer_on_the_resume_line() =>
        _logs.AtLevel(LogLevel.Information).Single().ShouldHaveIdentity(_observerKey, _job.Type, _job.Id);

    [Fact] void should_report_concluded_and_total_steps_on_the_resume_line()
    {
        var values = _logs.AtLevel(LogLevel.Information).Single().Values;
        values["ConcludedSteps"].ShouldEqual(6);
        values["TotalSteps"].ShouldEqual(10);
    }
}
