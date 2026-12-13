// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation;

namespace Cratis.Chronicle.Services.Observation.for_Observers.when_waiting_for_caught_up;

public class and_the_event_types_of_the_projection_have_never_been_appended : given.a_log_with_event_type_tails
{
    WaitForObserverCompletionResponse _result;

    void Establish()
    {
        LogTail(100);
        AddObserver("projection-a", 0, Concepts.Observation.ObserverType.Projection, "a-recorded");
    }

    async Task Because() => _result = await _observers.WaitForCaughtUp(new WaitForObserversCaughtUpRequest
    {
        EventStore = "event-store",
        Namespace = "event-store-namespace",
        EventSequenceId = Concepts.EventSequences.EventSequenceId.Log,
        ObserverIds = ["projection-a"],
        TimeoutMilliseconds = 1
    });

    [Fact] void should_be_caught_up() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_not_have_outstanding_observers() => _result.OutstandingObservers.ShouldBeEmpty();
}
