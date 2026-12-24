// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer;

[PerFactSpecificationLifecycle]
public class when_routing_with_an_ownerless_reactor_replay : given.an_observer_with_an_ownerless_partition_replay
{
    protected override ObserverType TypeOfObserver => ObserverType.Reactor;

    Task Because() => RouteAndRepair();

    [Fact] void should_say_that_the_partition_has_to_be_replayed() => Failed.Single().LastAttempt.Messages.ShouldContainOnly(Observer.InterruptedReplayReason);
    [Fact] void should_quarantine_the_partition() => Failed.Single().IsQuarantined.ShouldBeTrue();
    [Fact] void should_no_longer_be_replaying_the_partition() => _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
    [Fact] void should_not_start_the_replay_by_itself() => _jobsManager.DidNotReceive()
        .Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(Arg.Any<ReplayObserverPartitionRequest>());
    [Fact] void should_not_start_a_catch_up() => _jobsManager.DidNotReceive()
        .Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Any<CatchUpObserverPartitionRequest>());
}
