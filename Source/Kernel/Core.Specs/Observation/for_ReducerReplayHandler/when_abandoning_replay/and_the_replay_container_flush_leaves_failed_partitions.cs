// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Observation.for_ReducerReplayHandler.when_abandoning_replay;

public class and_the_replay_container_flush_leaves_failed_partitions : given.a_reducer_replay_handler
{
    readonly FailedPartition _failed = new("partition", EventSequenceNumber.First);
    readonly List<FailedPartition> _returned = [];

    void Establish()
    {
        _sink.EndBulk(_owner).Returns(Task.FromResult<IEnumerable<FailedPartition>>([_failed]));
        _sink.ReturnFailures(_owner, Arg.Do<IEnumerable<FailedPartition>>(_returned.AddRange));
    }

    Task Because() => _handler.AbandonReplayFor(_observerDetails);

    [Fact] void should_give_the_failures_back_to_the_sink() => _returned.ShouldContainOnly([_failed]);
    [Fact] void should_not_record_them_with_the_observer() => _observer.ReceivedCalls().ShouldBeEmpty();
}
