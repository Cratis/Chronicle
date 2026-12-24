// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_JobsManagerExtensions.when_starting_or_resuming_an_observer_job;

public class and_the_observer_moves_on_while_the_request_is_stamped : given.a_jobs_manager
{
    bool _canStart = true;

    async Task Because() => await StartOrResumeWith(
        stampBeforeStart: request =>
        {
            _canStart = false;
            return Task.FromResult(request);
        },
        canStart: () => _canStart);

    [Fact] async Task should_not_start_the_job() => await _jobsManager.DidNotReceive().Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>());
    [Fact] void should_report_no_job() => _result.ShouldEqual(JobId.NotSet);
}
