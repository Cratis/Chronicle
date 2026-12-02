// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Monads;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.for_Observer.when_nudging_stalled_jobs;

public class and_the_stalled_job_cannot_be_resumed : given.a_stalled_job_with_recorded_logs
{
    void Establish() => ResumeAnswers(Result.Failed<ResumeJobSuccess, ResumeJobError>(CannotResumeJobError.JobCannotBeResumed));

    async Task Because()
    {
        await _observer.NudgeStalledJobs();
        AdvanceClock();
        await _observer.NudgeStalledJobs();
        await _observer.NudgeStalledJobs();
    }

    [Fact] async Task should_wait_a_full_stall_period_before_trying_again() => await _jobsManager.Received(1).ResumeIfRunning(_job.Id);

    [Fact] void should_name_the_job_type_and_the_observer_on_the_stop_line() =>
        _logs.AtLevel(LogLevel.Warning).Single().ShouldHaveIdentity(_observerKey, _job.Type, _job.Id);
}
