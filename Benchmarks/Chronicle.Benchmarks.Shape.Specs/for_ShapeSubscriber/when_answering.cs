// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Events;
using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Contracts.Observation.Reducers;
using Cratis.Specifications;
using Xunit;

namespace Cratis.Chronicle.Benchmarks.Shape.for_ShapeSubscriber;

public class when_answering : Specification
{
    ShapeSubscriber _subscriber = null!;

    void Establish() => _subscriber = ShapeSubscriber.Answering();

    [Fact]
    async Task should_acknowledge_the_last_event_of_a_reactor_delivery_immediately()
    {
        var answer = _subscriber.Answer(new EventsToObserve { DeliveryId = 12, Partition = "first", Events = [Event(3), Event(17)] }, CancellationToken.None);
        answer.IsCompletedSuccessfully.ShouldBeTrue();
        var result = await answer;

        (result.DeliveryId, result.Partition, result.State, result.LastSuccessfulObservation).ShouldEqual((12UL, "first", ObservationState.Success, 17UL));
        result.Partitions.ShouldBeEmpty();
    }

    [Fact]
    async Task should_acknowledge_each_partition_of_a_reactor_page()
    {
        var delivery = new EventsToObserve
        {
            DeliveryId = 12,
            Partitions =
            [
                new() { Partition = "first", Events = [Event(3), Event(17)] },
                new() { Partition = "second", Events = [Event(5)] }
            ]
        };

        var result = await _subscriber.Answer(delivery, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5));

        (result.DeliveryId, result.State).ShouldEqual((12UL, ObservationState.None));
        result.Partitions.Select(partition => (partition.Partition, partition.State, partition.LastSuccessfulObservation))
            .ShouldEqual([("first", ObservationState.Success, 17UL), ("second", ObservationState.Success, 5UL)]);
    }

    [Theory]
    [InlineData(null, "{}")]
    [InlineData("{\"count\":1}", "{\"count\":1}")]
    async Task should_acknowledge_the_last_event_of_a_reducer_delivery_and_return_its_state(string? initialState, string expectedState)
    {
        var delivery = new ReduceOperationMessage
        {
            DeliveryId = 12,
            Partition = "first",
            Events = [Event(3), Event(17)],
            InitialState = initialState
        };

        var answer = _subscriber.Answer(delivery, CancellationToken.None);
        answer.IsCompletedSuccessfully.ShouldBeTrue();
        var result = await answer;

        (result.DeliveryId, result.Partition, result.State, result.LastSuccessfulObservation).ShouldEqual((12UL, "first", ObservationState.Success, 17UL));
        result.ReadModelState.ShouldEqual(expectedState);
        result.Partitions.ShouldBeEmpty();
    }

    [Fact]
    async Task should_acknowledge_each_partition_of_a_reducer_page_with_its_own_state()
    {
        const string initialState = "{\"count\":1}";
        var delivery = new ReduceOperationMessage
        {
            DeliveryId = 12,
            Partitions =
            [
                new() { Partition = "first", Events = [Event(3), Event(17)], InitialState = initialState },
                new() { Partition = "second" }
            ]
        };

        var result = await _subscriber.Answer(delivery, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5));

        (result.DeliveryId, result.State).ShouldEqual((12UL, ObservationState.None));
        result.Partitions.Select(partition => (partition.Partition, partition.State, partition.LastSuccessfulObservation, partition.ReadModelState))
            .ShouldEqual([("first", ObservationState.Success, 17UL, initialState), ("second", ObservationState.Success, ulong.MaxValue, "{}")]);
    }

    static AppendedEvent Event(ulong sequenceNumber) => new() { Context = new() { SequenceNumber = sequenceNumber } };
}
