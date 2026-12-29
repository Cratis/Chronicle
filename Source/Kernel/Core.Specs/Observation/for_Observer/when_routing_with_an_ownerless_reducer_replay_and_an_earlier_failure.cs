// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_routing_with_an_ownerless_reducer_replay_and_an_earlier_failure : given.an_observer_with_an_ownerless_partition_replay
{
    protected override void BeforeActivation() => GivenAnEarlierFailureAt(30UL);

    Task Because() => RouteAndRepair();

    [Fact] void should_not_move_the_failure_past_what_was_not_replayed() => Failed.Single().LastAttempt.SequenceNumber.ShouldEqual((EventSequenceNumber)30UL);
}
