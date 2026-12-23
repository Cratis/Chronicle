// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_routing_with_an_ownerless_reducer_replay : given.an_observer_with_an_ownerless_partition_replay
{
    Task Because() => RouteAndRepair();

    [Fact] void should_fail_the_partition_after_the_position_of_the_row() => Failed.Single().LastAttempt.SequenceNumber.ShouldEqual((EventSequenceNumber)46UL);
    [Fact] void should_no_longer_be_replaying_the_partition() => _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
    [Fact] void should_settle_the_writes_of_every_silo_first() => _observerServiceClient.Received(1).SettleWritesFor(Arg.Is<ObserverDetails>(_ => _.Type == ObserverType.Reducer), _partition);
}
