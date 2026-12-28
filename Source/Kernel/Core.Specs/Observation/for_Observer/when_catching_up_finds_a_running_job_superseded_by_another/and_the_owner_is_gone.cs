// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Observation.for_JobsManagerExtensions.given;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Observation.for_Observer.when_catching_up_finds_a_running_job_superseded_by_another;

/// <summary>
/// The superseded job may be the only one that still delivers events below the observer's position (Cratis/Chronicle#7081),
/// so it is neither stopped nor replaced (Cratis/Chronicle#7079).
/// </summary>
public class and_the_owner_is_gone : given.an_observer_behind_with_recorded_catch_up_jobs
{
    readonly RecordingObserverJobLogger<Observer> _logs = new();
    readonly JobId _superseded = JobId.New();

    protected override ILogger<Observer> CreateLogger() => _logs;

    void Because()
    {
        _turns.Complete(CatchUp());
        var request = _started[0].Request;
        _started[0] = (_superseded, request with { OwnershipEpoch = request.OwnershipEpoch!.Value + 100 });
        _logs.Clear();

        _turns.Complete(CatchUp());
    }

    [Fact] void should_not_start_a_catch_up_next_to_it() => _started.Count.ShouldEqual(1);
    [Fact] void should_not_stop_it() => _jobsManager.DidNotReceive().Stop(Arg.Any<JobId>());
    [Fact] void should_warn_that_it_waits_for_it() => _logs.AtLevel(LogLevel.Warning).Count(_ => Equals(_.Values.GetValueOrDefault("JobId"), _superseded)).ShouldEqual(1);
}
