// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Observation.Reducers.Clients.for_ReducerObserverSubscriber.when_the_sink_write_fails;

public class and_the_partition_was_refused_before_the_client_was_called : given.a_subscriber_whose_sink_write_fails
{
    protected override IReadOnlyCollection<FailedPartition> FailedPartitions => [new(Partition, 13UL) { IsRefusalOnly = true }];

    void Establish() =>
        _firstPipeline.Reduce(Arg.Any<ReducerContext>(), Arg.Any<ReducerDelegate>(), Arg.Any<bool>())
            .Returns(_ => Task.FromException<ReadModelChangeNotification?>(new ReducerSinkWriteFailed(FailedPartitions)));

    Task Because() => Deliver(13UL);

    [Fact] void should_not_count_as_a_failed_attempt() => _result.IsRefusalOnly.ShouldBeTrue();
    [Fact] void should_retry_from_the_refused_event() => _result.FailedAt.Value.ShouldEqual(13UL);
}
