// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_partition_recovers_around_a_catch_up;

/// <summary>
/// The walk has left the partition out, and another event of it is stored by the time its retry reports success.
/// </summary>
public class and_it_recovers_during_the_walk : given.a_failing_partition_during_a_catch_up_walk
{
    async Task Establish()
    {
        await StartWalk();
        Append(9UL, Partition);
        Append(12UL, "other");
    }

    async Task Because()
    {
        await RetrySucceeds();
        await ConcludeWalk();
    }

    [Fact] void should_have_an_accepted_walk() => _walkAccepted.ShouldBeTrue();
    [Fact] void should_have_left_the_partition_out_of_the_walk() => _skippedByWalk.ShouldContain((Key)Partition);
    [Fact] void should_have_resolved_the_failure() => _failedPartitionsStorage.State.Partitions.ShouldBeEmpty();
    [Fact] void should_handle_or_own_the_skipped_event() => IsHandledOrOwned(9UL).ShouldBeTrue();
}
