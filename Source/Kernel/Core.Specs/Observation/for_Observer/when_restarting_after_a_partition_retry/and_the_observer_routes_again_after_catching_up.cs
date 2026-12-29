// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;

namespace Cratis.Chronicle.Observation.for_Observer.when_restarting_after_a_partition_retry;

public class and_the_observer_routes_again_after_catching_up : given.a_retry_and_an_event_the_observer_has_not_been_told_about
{
    async Task Establish() => await RetryAndRestart();

    async Task Because()
    {
        await _observer.CaughtUp(JobId.NotSet, _undelivered, EventSequenceNumber.Unavailable);
        _jobsManager.ClearReceivedCalls();
        await _observer.TransitionTo<Routing>();
    }

    [Fact] void should_not_start_another_catch_up() => StartedRequests<CatchUpObserverRequest>().Length.ShouldEqual(0);
}
