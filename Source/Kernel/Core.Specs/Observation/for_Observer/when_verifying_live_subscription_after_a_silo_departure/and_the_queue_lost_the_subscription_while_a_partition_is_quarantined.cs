// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.for_Observer.given;

namespace Cratis.Chronicle.Observation.for_Observer.when_verifying_live_subscription_after_a_silo_departure;

public class and_the_queue_lost_the_subscription_while_a_partition_is_quarantined : an_observer_with_a_failed_partition_and_a_queue_subscription
{
    void Establish() => Failure.IsQuarantined = true;

    Task Because() => RecoverAndDeliver(_observer.VerifyLiveSubscriptionAfterDeparture);

    [Fact] void should_restore_the_queue_subscription() => _queueHoldsSubscription.ShouldBeTrue();
    [Fact] void should_deliver_only_the_healthy_partitions_events_in_order() => ShouldHaveDeliveredOnlyHealthyEvents();
    [Fact] void should_leave_the_partition_quarantined() => Failure.IsQuarantined.ShouldBeTrue();
    [Fact] void should_not_start_a_retry() => ShouldNotHaveStartedARetry();
}
