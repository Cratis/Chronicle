// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation;

namespace Cratis.Chronicle.Services.Observation.for_Observers.when_waiting_for_caught_up;

public class and_the_projection_has_not_handled_the_newest_event_of_its_types : given.a_log_with_event_type_tails
{
    WaitForObserverCompletionResponse _result;

    void Establish()
    {
        LogTail(100, ("a-recorded", 90));
        AddObserver("projection-a", 10, Concepts.Observation.ObserverType.Projection, "a-recorded");
    }

    async Task Because() => _result = await _observers.WaitForCaughtUp(new WaitForObserversCaughtUpRequest
    {
        EventStore = "event-store",
        Namespace = "event-store-namespace",
        EventSequenceId = Concepts.EventSequences.EventSequenceId.Log,
        ObserverIds = ["projection-a"],
        TimeoutMilliseconds = 1
    });

    [Fact] void should_time_out() => _result.TimedOut.ShouldBeTrue();
    [Fact] void should_not_be_caught_up() => _result.IsSuccess.ShouldBeFalse();
    [Fact] void should_name_the_outstanding_projection() => _result.OutstandingObservers.ShouldContainOnly("projection-a");
}
