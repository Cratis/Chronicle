// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_a_partition_recovers_around_a_catch_up;

[PerFactSpecificationLifecycle]
public class and_the_next_event_was_not_part_of_the_walk : given.a_failing_partition_during_a_catch_up_walk
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_not_start_a_partition_catch_up(bool has_an_event_after_the_walk)
    {
        await StartWalk();
        await RetrySucceeds();
        Append(12UL, "other");
        if (has_an_event_after_the_walk) Append(14UL, Partition);

        await ConcludeWalk();

        _partitionCatchUps.ShouldBeEmpty();
        _failedPartitionsStorage.State.Partitions.ShouldBeEmpty();
        if (has_an_event_after_the_walk) IsHandledOrOwned(14UL).ShouldBeTrue();
    }
}
