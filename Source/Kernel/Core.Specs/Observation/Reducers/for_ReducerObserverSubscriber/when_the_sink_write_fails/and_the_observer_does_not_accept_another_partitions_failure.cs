// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using FailedPartition = Cratis.Chronicle.Storage.Sinks.FailedPartition;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_the_sink_write_fails;

public class and_the_observer_does_not_accept_another_partitions_failure : given.a_subscriber_whose_sink_write_fails
{
    readonly FailedPartition _own = new(Partition, 13UL);
    readonly List<FailedPartition> _returned = [];
    Exception? _error;

    protected override IReadOnlyCollection<FailedPartition> FailedPartitions => [_other, _own];

    void Establish()
    {
        _observer.PartitionFailed(Arg.Any<Key>(), Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), Arg.Any<FailureKind>())
            .Returns(_ => Task.FromException(new TimeoutException()));
        _firstPipeline.ReturnFailures(Arg.Do<IEnumerable<FailedPartition>>(_returned.AddRange));
    }

    async Task Because() => _error = await Catch.Exception(() => Deliver(13UL));

    [Fact] void should_fail_the_delivery() => _error.ShouldNotBeNull();
    [Fact] void should_give_both_failures_back() => _returned.ShouldContainOnly([_other, _own]);
}
