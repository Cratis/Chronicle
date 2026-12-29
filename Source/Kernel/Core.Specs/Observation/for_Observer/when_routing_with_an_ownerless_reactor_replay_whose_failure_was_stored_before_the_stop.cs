// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer;

[PerFactSpecificationLifecycle]
public class when_routing_with_an_ownerless_reactor_replay_whose_failure_was_stored_before_the_stop : given.an_observer_with_an_ownerless_partition_replay
{
    protected override ObserverType TypeOfObserver => ObserverType.Reactor;

    protected override void BeforeActivation()
    {
        GivenAnEarlierFailureAt(EventSequenceNumber.Unavailable, message: Observer.InterruptedReplayReason);
        _failedPartitionsStorage.State.Quarantine(_partition);
    }

    Task Because() => RouteAndRepair();

    [Fact] void should_not_record_the_failure_twice() => Failed.Single().Attempts.Count().ShouldEqual(1);
    [Fact] void should_no_longer_be_replaying_the_partition() => _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
}
