// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.for_JobsManagerExtensions.when_starting_or_resuming_an_observer_job;

/// <summary>
/// Starting can legitimately fail - a node joining a cluster where another node already took the same observer job.
/// The observer's watchdog retries later, so a failed start must not take the caller down, and must not be reported
/// as a job id nobody can wait on.
/// </summary>
[Collection(nameof(given.job_types_collection))]
public class and_starting_a_new_job_fails : given.a_jobs_manager
{
    void Establish() =>
        _jobsManager
            .Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Failed(StartJobError.Unknown)));

    async Task Because()
    {
        var original = JobTypes.Instance;
        var types = Substitute.For<ITypes>();
        types.FindMultiple<IJob>().Returns([typeof(CatchUpObserver)]);
        try
        {
            _ = new JobTypes(types);
            await StartOrResume();
        }
        finally
        {
            typeof(JobTypes).GetProperty(nameof(JobTypes.Instance))!.SetValue(null, original);
        }
    }

    [Fact] void should_not_report_a_job() => _result.ShouldEqual(JobId.NotSet);
    [Fact] void should_still_have_told_the_caller_it_was_starting() => _onStartNewWasCalled.ShouldBeTrue();

    [Fact] void should_name_the_registered_job_type_and_the_observer_but_no_job_id_on_the_start_failure_line() =>
        _logs.AtLevel(LogLevel.Warning).Single().ShouldHaveIdentity(_observerKey, new JobType(nameof(CatchUpObserver)));
}
