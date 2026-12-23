// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_the_retry_of_an_ownerless_replay_finds_the_row_past_the_last_event : given.an_observer_with_an_ownerless_partition_replay
{
    void Establish() => _sink.GetLastHandledPosition(_partition).Returns(Task.FromResult(LastHandledPosition.At(50UL)));

    async Task Because()
    {
        await RouteAndRepair();

        // What the retry job reports when there is nothing left to read.
        await _observer.FailedPartitionRecovered(_partition, 51UL, EventSequenceNumber.Unavailable);
    }

    [Fact] void should_leave_no_failed_partition() => Failed.Where(_ => !_.IsResolved).ShouldBeEmpty();
    [Fact] void should_no_longer_be_replaying_the_partition() => _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
}
