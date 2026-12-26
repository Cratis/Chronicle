// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_partition_recovers_around_a_catch_up;

/// <summary>
/// An event the walk left out is followed by a later one that is handed to the observer right after the walk concludes.
/// </summary>
public class and_a_later_event_is_delivered_live_first : given.a_failing_partition_during_a_catch_up_walk
{
    async Task Establish()
    {
        await StartWalk();
        await RetrySucceeds();
        Append(9UL, Partition);
        Append(12UL, "other");
        await ConcludeWalk();
        Append(13UL, Partition);
    }

    Task Because() => _observer.Handle((Key)Partition, [_log[^1]]);

    [Fact] void should_have_left_the_partition_out_of_the_walk() => _skippedByWalk.ShouldContain((Key)Partition);
    [Fact] void should_have_resolved_the_failure() => _failedPartitionsStorage.State.Partitions.ShouldBeEmpty();
    [Fact] void should_handle_or_own_the_later_event() => IsHandledOrOwned(13UL).ShouldBeTrue();
    [Fact] void should_handle_or_own_the_skipped_event() => IsHandledOrOwned(9UL).ShouldBeTrue();
}
