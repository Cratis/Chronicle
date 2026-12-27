// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_partition_recovers_around_a_catch_up;

/// <summary>
/// The queue has stopped delivering to the observer, so an event appended after the retry succeeded is only in storage when
/// the walk passes it.
/// </summary>
public class and_an_event_was_appended_before_the_observer_subscribed : given.a_failing_partition_during_a_catch_up_walk
{
    int _catchUpsStartedByTheRecovery;

    async Task Establish()
    {
        await StartWalk();
        await RetrySucceeds();
        _catchUpsStartedByTheRecovery = _partitionCatchUps.Count;
        Append(9UL, Partition);
        Append(12UL, "other");
    }

    Task Because() => ConcludeWalk();

    [Fact] void should_have_an_accepted_walk() => _walkAccepted.ShouldBeTrue();
    [Fact] void should_have_left_the_partition_out_of_the_walk() => _skippedByWalk.ShouldContain((Key)Partition);
    [Fact] void should_have_resolved_the_failure() => _failedPartitionsStorage.State.Partitions.ShouldBeEmpty();
    [Fact] void should_not_have_seen_the_event_when_recovering() => _catchUpsStartedByTheRecovery.ShouldEqual(0);
    [Fact] void should_handle_or_own_the_skipped_event() => IsHandledOrOwned(9UL).ShouldBeTrue();
}
