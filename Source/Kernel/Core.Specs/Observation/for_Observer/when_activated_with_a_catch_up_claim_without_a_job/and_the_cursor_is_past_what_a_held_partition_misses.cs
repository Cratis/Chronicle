// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_activated_with_a_catch_up_claim_without_a_job;

public class and_the_cursor_is_past_what_a_held_partition_misses : given.a_stored_catch_up_claim
{
    async Task Establish()
    {
        await DeliverLaterEventOfAnotherPartition();
        StoreClaimFor(JobId.NotSet);
    }

    Task Because() => LoseTheCatchUpAndRestart();

    [Fact] void should_catch_up_the_partition_from_the_waiting_event() => PartitionsCaughtUpFromTheWaitingEvent.ShouldContainOnly(_waitingPartition);
    [Fact] void should_not_record_a_failure() => _failedPartitionsStorage.State.IsFailed(_waitingPartition).ShouldBeFalse();
    [Fact] void should_drop_the_stored_claim() => StoredClaim.ShouldBeNull();
    [Fact] void should_log_the_dropped_claim() => DroppedClaimMessages.Count().ShouldEqual(1);
}
