// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer;

[PerFactSpecificationLifecycle]
public class when_routing_with_an_ownerless_reactor_replay_of_a_partition_that_failed_earlier : given.an_observer_with_an_ownerless_partition_replay
{
    protected override ObserverType TypeOfObserver => ObserverType.Reactor;

    protected override void BeforeActivation() => GivenAnEarlierFailureAt(12UL);

    Task Because() => RouteAndRepair();

    [Fact] void should_keep_the_earlier_attempt() => Failed.Single().Attempts.SelectMany(_ => _.Messages).ShouldContainOnly("earlier", Observer.InterruptedReplayReason);
    [Fact] void should_quarantine_the_partition() => Failed.Single().IsQuarantined.ShouldBeTrue();
}
