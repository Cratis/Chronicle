// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.for_Observer.given;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_verifying_live_subscription_after_a_silo_departure;

public class and_the_queue_is_lost_during_backoff_with_a_failed_partition : an_observer_with_a_failed_partition_and_a_queue_subscription
{
    bool _subscribedDuringBackoff;
    int _catchUpsDuringBackoff;

    void Establish()
    {
        _queueHoldsSubscription = false;
        _observer.CatchUpBackoffUntil = DateTimeOffset.UtcNow.AddMinutes(1);
    }

    async Task Because()
    {
        await _observer.VerifyLiveSubscriptionAfterDeparture();
        _subscribedDuringBackoff = _queueHoldsSubscription;
        _catchUpsDuringBackoff = StartedRequests<CatchUpObserverRequest>().Count();

        _observer.CatchUpBackoffUntil = DateTimeOffset.UtcNow.AddSeconds(-1);
        await RecoverAndDeliver(_observer.RunWatchdogAsync);
    }

    [Fact] void should_leave_the_queue_subscription_untouched_during_backoff() => _subscribedDuringBackoff.ShouldBeFalse();
    [Fact] void should_not_start_catch_up_during_backoff() => _catchUpsDuringBackoff.ShouldEqual(0);
    [Fact] void should_resume_delivery_to_the_healthy_partition_after_backoff() => ShouldHaveDeliveredOnlyHealthyEvents();
}
