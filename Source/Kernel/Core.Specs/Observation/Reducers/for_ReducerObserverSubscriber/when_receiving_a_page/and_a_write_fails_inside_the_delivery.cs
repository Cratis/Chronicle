// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_receiving_a_page;

public class and_a_write_fails_inside_the_delivery : given.a_page_subscriber
{
    const string Partition = "second";
    ObserverPartitionBatch[] _batches;

    void Establish()
    {
        _clientResults[Partition] = _clientResults[Partition] with { ObserverResult = ObserverSubscriberResult.Ok(15UL) };
        var events = new[] { 13UL, 14UL, 15UL }.Select(position =>
            AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(new EventType("the-event", 1), position)).ToArray();
        _batches = [Batches[0], new((Key)Partition, events)];
        _writeFailures.Add(new((Key)Partition, 15UL));
    }

    Task Because() => Deliver(_batches);

    [Fact] void should_retry_from_the_first_delivered_event() => ResultFor(Partition).FailedAt.Value.ShouldEqual(13UL);
}
