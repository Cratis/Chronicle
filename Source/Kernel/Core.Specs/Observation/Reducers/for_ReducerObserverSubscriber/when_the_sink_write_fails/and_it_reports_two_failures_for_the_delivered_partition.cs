// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_the_sink_write_fails;

public class and_it_reports_two_failures_for_the_delivered_partition : given.a_subscriber_whose_sink_write_fails
{
    readonly ulong[] _earliestPositions = [10UL, 14UL];
    readonly Dictionary<ulong, ObserverSubscriberResult> _results = [];
    ulong _earliest;

    protected override IReadOnlyCollection<FailedPartition> FailedPartitions => [new(Partition, 15UL), new(Partition, _earliest)];

    async Task Because()
    {
        foreach (var position in _earliestPositions)
        {
            _earliest = position;
            await Deliver(13UL, 14UL, 15UL);
            _results.Add(position, _result);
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
