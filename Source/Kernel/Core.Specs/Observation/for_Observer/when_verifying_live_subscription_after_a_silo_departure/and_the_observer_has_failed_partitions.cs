// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.for_Observer.given;

namespace Cratis.Chronicle.Observation.for_Observer.when_verifying_live_subscription_after_a_silo_departure;

public class and_the_observer_has_failed_partitions : an_observer_with_a_failed_partition_and_a_queue_subscription
{
    Task Establish() => StartAndLeaveRetryRunning();

    Task Because() => RecoverAndDeliver(_observer.VerifyLiveSubscriptionAfterDeparture);

    [Fact] void should_restore_the_queue_subscription() => _queueHoldsSubscription.ShouldBeTrue();
    [Fact] void should_deliver_the_healthy_partitions_events_in_order_without_delivering_the_failed_partitions_events() => ShouldHaveDeliveredOnlyHealthyEvents();
    [Fact] void should_leave_the_failed_partition_to_its_original_retry() => ShouldHaveStartedOnlyTheOriginalRetry();
}
