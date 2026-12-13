// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation;

namespace Cratis.Chronicle.Services.Observation.for_Observers.when_waiting_for_caught_up;

public class and_the_projection_has_failed_partitions : given.a_log_with_event_type_tails
{
    WaitForObserverCompletionResponse _result;

    void Establish()
    {
        LogTail(100, ("a-recorded", 90));
        AddObserver("projection-a", 10, Concepts.Observation.ObserverType.Projection, "a-recorded");
        _failedPartitionsStorage.GetFor(Arg.Any<IEnumerable<Concepts.Observation.ObserverId>>()).Returns(new Concepts.Observation.FailedPartitions
        {
            Partitions =
            [
                new()
                {
                    ObserverId = "projection-a",
                    Partition = Concepts.Keys.Key.Undefined
                }
            ]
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

    [Fact] void should_not_be_caught_up() => _result.IsSuccess.ShouldBeFalse();
    [Fact] void should_return_the_failed_partition() => _result.FailedPartitions.Count().ShouldEqual(1);
}
