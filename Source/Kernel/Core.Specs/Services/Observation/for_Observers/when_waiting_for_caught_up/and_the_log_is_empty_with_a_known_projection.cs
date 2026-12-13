// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Contracts.Observation;

namespace Cratis.Chronicle.Services.Observation.for_Observers.when_waiting_for_caught_up;

public class and_the_log_is_empty_with_a_known_projection : given.a_log_with_event_type_tails
{
    WaitForObserverCompletionResponse _result;

    void Establish()
    {
        LogTail(EventSequenceNumber.Unavailable.Value);
        AddObserver("projection-a", EventSequenceNumber.Unavailable.Value, Concepts.Observation.ObserverType.Projection);
    }

    async Task Because() => _result = await _observers.WaitForCaughtUp(new WaitForObserversCaughtUpRequest
    {
        EventStore = "event-store",
        Namespace = "event-store-namespace",
        EventSequenceId = Concepts.EventSequences.EventSequenceId.Log,
        ObserverIds = ["projection-a"],
        TimeoutMilliseconds = 1
    });

    [Fact]
    void should_succeed_without_waiting_for_the_first_event()
    {
        _result.IsSuccess.ShouldBeTrue();
        _result.TimedOut.ShouldBeFalse();
        _result.OutstandingObservers.ShouldBeEmpty();
    }
}
