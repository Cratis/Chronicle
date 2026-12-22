// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_routing_with_an_ownerless_reducer_replay_below_the_release_floor : given.an_observer_with_an_ownerless_partition_replay
{
    protected override bool SettleFloorIsReached => false;

    Task Because() => RouteAndRepair();

    [Fact] void should_keep_the_partition_replaying() => _stateStorage.State.ReplayingPartitions.ShouldContain(_partition);
    [Fact] void should_not_ask_the_silos_to_settle_writes() => _observerServiceClient.DidNotReceiveWithAnyArgs().SettleWritesFor(default!, default!);
}
