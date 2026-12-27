// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_receiving_a_page;

public class and_writes_fail_twice_for_one_partition : given.a_page_subscriber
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
        _writeFailures.Add(new((Key)Partition, 10UL));
    }

    Task Because() => Deliver(_batches);

    [Fact] void should_report_the_earliest_own_failure() => ResultFor(Partition).FailedAt.Value.ShouldEqual(10UL);
    [Fact] void should_identify_the_failed_partition() => ResultFor(Partition).FailedPartition.ShouldEqual((Key)Partition);
    [Fact] void should_fail_the_partition() => ResultFor(Partition).State.ShouldEqual(ObserverSubscriberState.Failed);
    [Fact] void should_not_report_any_events_as_handled() => ResultFor(Partition).LastSuccessfulObservation.ShouldEqual(EventSequenceNumber.Unavailable);
}
