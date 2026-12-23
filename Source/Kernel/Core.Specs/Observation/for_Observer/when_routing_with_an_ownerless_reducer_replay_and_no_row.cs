// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_routing_with_an_ownerless_reducer_replay_and_no_row : given.an_observer_with_an_ownerless_partition_replay
{
    void Establish() => _sink.GetLastHandledPosition(_partition).Returns(Task.FromResult(LastHandledPosition.NoRow));

    Task Because() => RouteAndRepair();

    [Fact] void should_fail_the_partition_at_the_first_event() => Failed.Single().LastAttempt.SequenceNumber.ShouldEqual(EventSequenceNumber.First);
    [Fact] void should_no_longer_be_replaying_the_partition() => _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
}
