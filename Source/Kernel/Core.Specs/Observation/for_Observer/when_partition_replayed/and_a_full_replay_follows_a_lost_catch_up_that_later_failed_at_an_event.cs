// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_replayed;

public class and_a_full_replay_follows_a_lost_catch_up_that_later_failed_at_an_event : given.a_lost_catch_up_that_later_failed_at_an_event
{
    Task Because() => CompleteReplay();

    [Fact] void should_resolve_the_failure() => PartitionIsFailed.ShouldBeFalse();
}
