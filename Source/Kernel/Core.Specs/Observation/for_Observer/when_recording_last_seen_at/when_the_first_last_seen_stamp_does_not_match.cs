// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_recording_last_seen_at;

public class when_the_first_last_seen_stamp_does_not_match : given.a_client_observer
{
    DateTimeOffset _subscribedAt;
    DateTimeOffset _refreshedAt;
    int _savesAfterSubscription;
    int _savesAfterFirstWatchdog;

    async Task Establish()
    {
        _subscribedAt = _clock.GetUtcNow();
        _eventStoreNamespaceStorage.Observers.SaveLastSeenAt(_observerId, _subscribedAt, _observerKey.EventSequenceId).Returns(false);
        await SubscribeClient();
        _savesAfterSubscription = LastSeenSaves;
    }

    async Task Because()
    {
        _clock.Advance(TimeSpan.FromMinutes(10));
        _refreshedAt = _clock.GetUtcNow();
        await _observer.RunWatchdogAsync();
        _savesAfterFirstWatchdog = LastSeenSaves;

        _clock.Advance(TimeSpan.FromMinutes(10));
        await _observer.RunWatchdogAsync();
    }

    [Fact] void should_attempt_only_once_on_subscription() => _savesAfterSubscription.ShouldEqual(1);
    [Fact] async Task should_attempt_to_stamp_the_subscription_time() =>
        await _eventStoreNamespaceStorage.Observers.Received(1).SaveLastSeenAt(_observerId, _subscribedAt, _observerKey.EventSequenceId);
    [Fact] void should_make_one_more_attempt_on_the_first_watchdog_call() => _savesAfterFirstWatchdog.ShouldEqual(2);
    [Fact] async Task should_stamp_the_current_time_on_the_first_watchdog_call() =>
        await _eventStoreNamespaceStorage.Observers.Received(1).SaveLastSeenAt(_observerId, _refreshedAt, _observerKey.EventSequenceId);
    [Fact] void should_throttle_the_next_watchdog_call_after_success() => LastSeenSaves.ShouldEqual(_savesAfterFirstWatchdog);
}
