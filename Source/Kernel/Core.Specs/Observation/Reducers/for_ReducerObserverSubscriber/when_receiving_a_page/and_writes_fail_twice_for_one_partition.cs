// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_receiving_a_page;

public class and_writes_fail_twice_for_one_partition : given.a_page_subscriber
{
    const string Partition = "second";
    readonly ulong[] _earliestPositions = [10UL, 14UL];
    readonly Dictionary<ulong, ObserverSubscriberResult> _results = [];

    void Establish() => _clientResults[Partition] = _clientResults[Partition] with { ObserverResult = ObserverSubscriberResult.Ok(15UL) };

    async Task Because()
    {
        var events = new[] { 13UL, 14UL, 15UL }.Select(position =>
            AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(new EventType("the-event", 1), position)).ToArray();
        var batches = new ObserverPartitionBatch[] { Batches[0], new((Key)Partition, events) };
        foreach (var position in _earliestPositions)
        {
            _writeFailures.Clear();
            _writeFailures.Add(new((Key)Partition, 15UL));
            _writeFailures.Add(new((Key)Partition, position));
            await Deliver(batches);
            _results.Add(position, ResultFor(Partition));
        }
    }

    [Theory]
    [InlineData(10UL)]
    [InlineData(14UL)]
    public void should_report_the_earliest_own_failure(ulong expected)
    {
        var result = _results[expected];
        result.FailedAt.Value.ShouldEqual(expected);
        result.FailedPartition.ShouldEqual((Key)Partition);
    }

    [Fact] void should_fail_both_deliveries() => _results.Values.All(result => result.State == ObserverSubscriberState.Failed).ShouldBeTrue();
    [Fact] void should_not_report_any_events_as_handled() => _results.Values.All(result => result.LastSuccessfulObservation == EventSequenceNumber.Unavailable).ShouldBeTrue();
}
