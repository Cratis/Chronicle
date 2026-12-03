// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Reactors.Clients;

namespace Cratis.Chronicle.Observation.for_Observer.when_recording_last_seen_at;

public class when_a_forced_stamp_misses_after_a_recent_success : given.a_client_observer
{
    DateTimeOffset _subscribedAt;
    DateTimeOffset _forcedAt;
    DateTimeOffset _refreshDeadline;
    int _savesAfterForcedStamp;
    int _savesBeforeDeadline;

    async Task Establish()
    {
        _subscribedAt = _clock.GetUtcNow();
        _forcedAt = _subscribedAt.AddMinutes(10);
        _refreshDeadline = _subscribedAt.AddHours(1);
        _eventStoreNamespaceStorage.Observers.SaveLastSeenAt(_observerId, _forcedAt, _observerKey.EventSequenceId).Returns(false);
        await SubscribeClient();
    }

    async Task Because()
    {
        _clock.Advance(_forcedAt - _clock.GetUtcNow());
        await _observer.Subscribe<IReactorObserverSubscriber>(ObserverType.Reactor, [event_type], SiloAddress.Zero, _client, isReplayable: false);
        _savesAfterForcedStamp = LastSeenSaves;

        _clock.Advance(_refreshDeadline.AddMinutes(-1) - _clock.GetUtcNow());
        await _observer.RunWatchdogAsync();
        _savesBeforeDeadline = LastSeenSaves;

        _clock.Advance(TimeSpan.FromMinutes(1));
        await _observer.RunWatchdogAsync();
    }

    [Fact] async Task should_stamp_the_original_subscription_time() =>
        await _eventStoreNamespaceStorage.Observers.Received(1).SaveLastSeenAt(_observerId, _subscribedAt, _observerKey.EventSequenceId);
    [Fact] async Task should_attempt_the_forced_stamp_within_the_refresh_interval() =>
        await _eventStoreNamespaceStorage.Observers.Received(1).SaveLastSeenAt(_observerId, _forcedAt, _observerKey.EventSequenceId);
    [Fact] void should_not_retry_the_forced_stamp() => _savesAfterForcedStamp.ShouldEqual(2);
    [Fact] void should_throttle_refresh_before_the_original_deadline() => _savesBeforeDeadline.ShouldEqual(_savesAfterForcedStamp);
    [Fact] async Task should_stamp_at_the_original_deadline() =>
        await _eventStoreNamespaceStorage.Observers.Received(1).SaveLastSeenAt(_observerId, _refreshDeadline, _observerKey.EventSequenceId);
    [Fact] void should_refresh_once_at_the_original_deadline() => LastSeenSaves.ShouldEqual(3);
}
