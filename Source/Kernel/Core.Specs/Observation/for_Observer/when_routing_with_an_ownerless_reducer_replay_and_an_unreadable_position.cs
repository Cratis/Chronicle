// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_routing_with_an_ownerless_reducer_replay_and_an_unreadable_position : given.an_observer_with_an_ownerless_partition_replay
{
    void Establish() => _sink.GetLastHandledPosition(_partition).Returns(Task.FromResult(LastHandledPosition.Unknown));

    Task Because() => RouteAndRepair();

    [Fact] void should_keep_the_partition_replaying() => _stateStorage.State.ReplayingPartitions.ShouldContain(_partition);
    [Fact] void should_recommend_a_replay() => _recommendationsManager.ReceivedCalls().Count(_ => _.GetMethodInfo().Name == "Add").ShouldEqual(1);
}
