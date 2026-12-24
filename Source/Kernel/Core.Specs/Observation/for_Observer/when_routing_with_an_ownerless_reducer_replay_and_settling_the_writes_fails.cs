// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_routing_with_an_ownerless_reducer_replay_and_settling_the_writes_fails : given.an_observer_with_an_ownerless_partition_replay
{
    void Establish() => _observerServiceClient.SettleWritesFor(Arg.Any<ObserverDetails>(), Arg.Any<Key>()).Returns(_ => Task.FromException(new InvalidOperationException("Settling failed")));

    Task Because() => RouteAndRepair();

    [Fact] void should_keep_the_partition_replaying() => _stateStorage.State.ReplayingPartitions.ShouldContain(_partition);
    [Fact] void should_not_fail_the_partition() => Failed.ShouldBeEmpty();
    [Fact] void should_not_read_the_read_model() => _sink.DidNotReceiveWithAnyArgs().GetLastHandledPosition(default!);
}
