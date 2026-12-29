// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.for_Observer.given;

namespace Cratis.Chronicle.Observation.for_Observer.when_watchdog_runs;

/// <summary>
/// A quarantined partition is deliberately stopped and nothing drives it forward, so it cannot stand in for the
/// recovery of an observer that fell off its queue: every healthy partition would stay silent with it.
/// </summary>
public class and_the_queue_no_longer_holds_the_subscription_while_a_partition_is_quarantined : an_observer_with_a_failed_partition_and_a_queue_subscription
{
    void Establish() => Failure.IsQuarantined = true;

    Task Because() => RecoverAndDeliver(() => _observer.RunWatchdogAsync());

    [Fact] void should_restore_the_queue_subscription() => _queueHoldsSubscription.ShouldBeTrue();
    [Fact] void should_deliver_only_the_healthy_partitions_events_in_order() => ShouldHaveDeliveredOnlyHealthyEvents();
    [Fact] void should_leave_the_partition_quarantined() => Failure.IsQuarantined.ShouldBeTrue();
    [Fact] void should_not_start_a_retry() => ShouldNotHaveStartedARetry();
}
