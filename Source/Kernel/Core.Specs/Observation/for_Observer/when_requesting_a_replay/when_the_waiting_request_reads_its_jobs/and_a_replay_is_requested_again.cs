// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_requesting_a_replay.when_the_waiting_request_reads_its_jobs;

public class and_a_replay_is_requested_again : given.a_waiting_request
{
    ReplayRequestOutcome _outcome;

    async Task Establish()
    {
        StorageSays(JobStatus.Removing);
        await Subscribe();
    }

    async Task Because() => _outcome = await _observer.RequestReplay();

    [Fact] void should_answer_that_the_replay_is_pending() => _outcome.ShouldEqual(ReplayRequestOutcome.Pending);
    [Fact] void should_replace_the_request() => (_stateStorage.State.ObserverWideClaim!.Epoch.Value > _epoch).ShouldBeTrue();
    [Fact] void should_not_take_over_the_job() => _stateStorage.State.ObserverWideClaim!.Job.ShouldEqual(JobId.NotSet);
    [Fact] void should_not_start_a_replay() => StartedReplays.ShouldEqual(0);
}
