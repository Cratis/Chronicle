// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_routing_with_an_ownerless_replay_without_a_job_of_a_reducer_that_can_be_rebuilt : given.an_observer_with_an_ownerless_partition_replay
{
    void Establish() => _sink.SupportsIsolatedReplace.Returns(true);

    Task Because() => RouteAndRepair();

    [Fact] void should_retry_from_the_first_event() => Failed.Single().EffectiveRetryStart.ShouldEqual(EventSequenceNumber.First);
    [Fact] void should_retry_as_part_of_a_replay() => Failed.Single().ReplayEpoch.ShouldNotBeNull();
}
