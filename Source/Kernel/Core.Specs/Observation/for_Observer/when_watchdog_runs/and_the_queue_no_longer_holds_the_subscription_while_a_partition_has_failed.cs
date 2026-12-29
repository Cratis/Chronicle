// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.for_Observer.given;

namespace Cratis.Chronicle.Observation.for_Observer.when_watchdog_runs;

public class and_the_queue_no_longer_holds_the_subscription_while_a_partition_has_failed : an_observer_with_a_failed_partition_and_a_queue_subscription
{
    Task Establish() => StartAndLeaveRetryRunning();

    Task Because() => RecoverAndDeliver(() => _observer.RunWatchdogAsync());

    [Fact] void should_restore_the_queue_subscription() => _queueHoldsSubscription.ShouldBeTrue();
    [Fact] void should_deliver_the_healthy_partitions_events_in_order_without_delivering_the_failed_partitions_events() => ShouldHaveDeliveredOnlyHealthyEvents();
    [Fact] void should_leave_the_failed_partition_to_its_original_retry() => ShouldHaveStartedOnlyTheOriginalRetry();
}
