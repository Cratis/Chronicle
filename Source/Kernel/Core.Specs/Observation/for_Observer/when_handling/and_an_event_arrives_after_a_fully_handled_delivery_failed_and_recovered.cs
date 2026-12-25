// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

/// <summary>
/// A recovered retry reports the position it started at as handled, even when no event was stored there.
/// </summary>
[PerFactSpecificationLifecycle]
public class and_an_event_arrives_after_a_fully_handled_delivery_failed_and_recovered : given.an_observer_with_subscription_for_specific_event_type
{
    const string FailedPartition = "Something";
    const string AnotherPartition = "Another";

    void Establish() => _stateStorage.State = _stateStorage.State with
    {
        NextEventSequenceNumber = 42UL,
        LastHandledEventSequenceNumber = 41UL
    };

    [Theory]
    [InlineData(FailedPartition, 1)]
    [InlineData(FailedPartition, 2)]
    [InlineData(AnotherPartition, 1)]
    [InlineData(AnotherPartition, 2)]
    public async Task should_deliver_the_event(string partition, int eventsInFailedDelivery)
    {
        var delivery = Enumerable.Range(42, eventsInFailedDelivery)
            .Select(_ => AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, (ulong)_))
            .ToArray();
        var lastDelivered = delivery[^1].Context.SequenceNumber;
        var next = AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, lastDelivered.Next());
        var delivered = new List<(Key Partition, EventSequenceNumber SequenceNumber)>();
        _subscriber
            .OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call =>
            {
                var events = call.Arg<IEnumerable<AppendedEvent>>().ToArray();
                delivered.AddRange(events.Select(_ => (call.Arg<Key>(), _.Context.SequenceNumber)));
                return events[^1].Context.SequenceNumber == lastDelivered
                    ? ObserverSubscriberResult.Failed(lastDelivered, "boom")
                    : ObserverSubscriberResult.Ok(events[^1].Context.SequenceNumber);
            });

        await _observer.Handle(FailedPartition, delivery);
        var retryStart = _failedPartitionsState.Partitions.Single().Attempts.Single().SequenceNumber;
        await _observer.FailedPartitionRecovered(FailedPartition, retryStart);
        await _observer.Handle(partition, [next]);

        delivered[^1].ShouldEqual(((Key)partition, next.Context.SequenceNumber));
    }
}
