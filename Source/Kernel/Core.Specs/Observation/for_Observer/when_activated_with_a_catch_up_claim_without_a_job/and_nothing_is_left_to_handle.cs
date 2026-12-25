// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_activated_with_a_catch_up_claim_without_a_job;

public class and_nothing_is_left_to_handle : given.a_stored_catch_up_claim
{
    void Establish()
    {
        StoreClaimFor(JobId.NotSet);
        HoldNoPartition();
        HandleEverything();
    }

    async Task Because()
    {
        await LoseTheCatchUpAndRestart();
        await RestartAndRoute();
    }

    [Fact] void should_drop_the_stored_claim() => StoredClaim.ShouldBeNull();
    [Fact] void should_log_it_only_the_first_time() => DroppedClaimMessages.Count().ShouldEqual(1);
    [Fact] void should_log_the_observer() => DroppedClaimMessages.Single().ShouldContain(_observerId.ToString());
    [Fact] void should_log_where_the_catch_up_would_have_started() => DroppedClaimMessages.Single().ShouldContain($"started from {_waitingEvent}");
    [Fact] void should_log_the_next_event_of_the_observer() => DroppedClaimMessages.Single().ShouldContain($"is {_laterEvent.Next()}");
}
