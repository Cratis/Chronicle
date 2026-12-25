// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_activated_with_a_catch_up_claim_without_a_job;

public class and_an_event_is_waiting : given.a_stored_catch_up_claim
{
    void Establish()
    {
        StoreClaimFor(JobId.NotSet);
        HoldNoPartition();
    }

    Task Because() => LoseTheCatchUpAndRestart();

    [Fact] void should_catch_up_from_the_waiting_event() => CatchUpsStartedFrom.ShouldContainOnly(_waitingEvent);
    [Fact] void should_log_the_dropped_claim() => DroppedClaimMessages.Count().ShouldEqual(1);
}
