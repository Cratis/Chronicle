// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation;

namespace Cratis.Chronicle.Services.Observation.for_Observers.when_waiting_for_caught_up;

public class and_a_caught_up_projection_has_a_failed_partition : given.a_log_with_event_type_tails
{
    WaitForObserverCompletionResponse _result;

    void Establish()
    {
        LogTail(100, ("a-recorded", 90));
        AddObserver("projection-a", 90, Concepts.Observation.ObserverType.Projection, "a-recorded");
        _failedPartitionsStorage.GetFor(Arg.Any<IEnumerable<Concepts.Observation.ObserverId>>()).Returns(new Concepts.Observation.FailedPartitions
        {
            Partitions = [new() { ObserverId = "projection-a", Partition = Concepts.Keys.Key.Undefined }]
        });
    }

    async Task Because() => _result = await _observers.WaitForCaughtUp(new WaitForObserversCaughtUpRequest
    {
        EventStore = "event-store",
        Namespace = "event-store-namespace",
        EventSequenceId = Concepts.EventSequences.EventSequenceId.Log,
        ObserverIds = ["projection-a"],
        TimeoutMilliseconds = 1
    });

    // A failed partition is not tied to the event that failed, so it is reported even when the observer has handled
    // everything up to the call: a failure from an event appended after the call is reported conservatively.
    [Fact] void should_report_the_wait_as_failed() => _result.IsSuccess.ShouldBeFalse();
    [Fact] void should_not_time_out() => _result.TimedOut.ShouldBeFalse();
    [Fact] void should_return_the_failed_partition() => _result.FailedPartitions.Count().ShouldEqual(1);
}
