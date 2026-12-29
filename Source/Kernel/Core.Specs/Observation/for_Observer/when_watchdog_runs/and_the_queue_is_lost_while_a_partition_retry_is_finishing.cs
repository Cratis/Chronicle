// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.for_Observer.given;

namespace Cratis.Chronicle.Observation.for_Observer.when_watchdog_runs;

public class and_the_queue_is_lost_while_a_partition_retry_is_finishing : an_observer_with_a_failed_partition_and_a_queue_subscription
{
    static readonly EventSequenceNumber _laterEvent = 5UL;
    bool _subscribedAfterSiloCheck;
    bool _subscribedAfterWatchdogCheck;

    /// <summary>
    /// Gets the event still owed to the healthy partition after the retry advances the cursor through 3.
    /// </summary>
    protected override EventSequenceNumber MissedHealthyEvent => 4UL;

    void Establish() => ListRetryAsRunningWhenStarted();

    async Task Because()
    {
        _queueHoldsSubscription = false;
        await Retry(beforeReporting: async () =>
        {
            // The retry has delivered its events but has not reported its progress to the observer yet.
            await _observer.VerifyLiveSubscriptionAfterDeparture();
            _subscribedAfterSiloCheck = _queueHoldsSubscription;
            await _observer.RunWatchdogAsync();
            _subscribedAfterWatchdogCheck = _queueHoldsSubscription;
        });
        HasOutstandingJobs();
        await _observer.RunWatchdogAsync();
        await LetTheObserverSettle();

        if (_queueHoldsSubscription)
        {
            var appended = _events.Append(_laterEvent.Value, partition.ToString());
            await _observer.Handle(partition, [appended]);
        }
    }

    [Fact] void should_leave_the_queue_alone_during_the_retry_after_a_silo_departure() => _subscribedAfterSiloCheck.ShouldBeFalse();
    [Fact] void should_leave_the_queue_alone_during_the_retry_on_the_watchdog_tick() => _subscribedAfterWatchdogCheck.ShouldBeFalse();
    [Fact] void should_not_start_the_partition_retry_twice() => ShouldHaveStartedOnlyTheOriginalRetry();
    [Fact] void should_restore_the_queue_on_the_next_watchdog_tick() => _queueHoldsSubscription.ShouldBeTrue();
    [Fact] void should_deliver_the_retried_events_once_then_the_missed_event_and_later_events() =>
        _receivedByHealthyClient.ShouldEqual(new EventSequenceNumber[] { failed_at, 2UL, 3UL, MissedHealthyEvent, _laterEvent });
}
