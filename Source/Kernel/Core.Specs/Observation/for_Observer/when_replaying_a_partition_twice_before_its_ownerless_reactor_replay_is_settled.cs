// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer;

[PerFactSpecificationLifecycle]
public class when_replaying_a_partition_twice_before_its_ownerless_reactor_replay_is_settled : given.an_observer_with_an_ownerless_partition_replay
{
    protected override ObserverType TypeOfObserver => ObserverType.Reactor;

    async Task Because()
    {
        await _observer.ReplayPartition(_partition);
        await _observer.ReplayPartition(_partition);
        await RouteAndRepair();
    }

    [Fact] void should_start_the_replay_once() => _jobsManager.Received(1)
        .Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(Arg.Is<ReplayObserverPartitionRequest>(_ => _.Key == _partition));
}
