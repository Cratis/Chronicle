// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_routing_with_an_ownerless_reactor_replay : given.an_observer_with_an_ownerless_partition_replay
{
    protected override ObserverType TypeOfObserver => ObserverType.Reactor;

    Task Because() => RouteAndRepair();

    [Fact] void should_keep_the_partition_replaying() => _stateStorage.State.ReplayingPartitions.ShouldContain(_partition);
    [Fact] void should_not_fail_the_partition() => Failed.ShouldBeEmpty();
    [Fact] void should_not_start_a_catch_up() => _jobsManager.DidNotReceive()
        .Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Any<CatchUpObserverPartitionRequest>());
}
