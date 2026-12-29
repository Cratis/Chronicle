// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.for_Observer.given;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_verifying_live_subscription_after_a_silo_departure;

public class and_the_subscription_is_intact_while_a_partition_has_failed : an_observer_with_a_failed_partition_and_a_queue_subscription
{
    Task Because() => _observer.VerifyLiveSubscriptionAfterDeparture();

    [Fact] void should_leave_the_subscription_in_place() => ShouldNotHaveReplacedTheQueueSubscription();
    [Fact] void should_not_start_a_catch_up() => StartedRequests<CatchUpObserverRequest>().ShouldBeEmpty();
    [Fact] void should_not_start_a_retry() => ShouldNotHaveStartedARetry();
}
