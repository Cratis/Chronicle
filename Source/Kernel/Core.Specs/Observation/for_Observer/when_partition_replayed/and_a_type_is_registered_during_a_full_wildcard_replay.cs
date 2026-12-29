// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_replayed;

public class and_a_type_is_registered_during_a_full_wildcard_replay : given.an_observer_and_a_partition_replay_job
{
    async Task Because()
    {
        var job = await StartReplay(wildcard: true);
        GivenRegisteredTypes(_eventType, new("order-shipped", EventTypeGeneration.First));
        await CompleteStep(job);
    }

    [Fact] void should_keep_the_failure() => PartitionIsFailed.ShouldBeTrue();
    [Fact] void should_release_the_partition() => PartitionIsHeld.ShouldBeFalse();
}
