// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Observation.for_ReducerReplayHandler.when_flushing_replay;

public class and_a_waiting_write_of_a_replaced_sink_fails : given.a_replay_with_writes_waiting_in_a_replaced_sink
{
    static readonly EventSequenceNumber _failedAt = 42UL;

    void Establish() => _failuresWhenSending = [new FailedPartition("partition", _failedAt)];

    async Task Because() => await _handler.FlushReplayFor(_observerDetails);

    [Fact] void should_record_the_failed_partition() => _observer.Received(1).PartitionFailed(Arg.Any<Key>(), _failedAt, Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), Arg.Any<Concepts.Observation.FailureKind>());
}
