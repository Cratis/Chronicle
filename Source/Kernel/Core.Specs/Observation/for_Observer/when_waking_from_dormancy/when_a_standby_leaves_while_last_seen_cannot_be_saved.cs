// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

public class when_a_standby_leaves_while_last_seen_cannot_be_saved : given.a_dormant_client_observer_with_a_standby
{
    ObserverDurableSubscription? _recordAfterDeparture;
    int _departureWrites;

    async Task Because()
    {
        _connectedClients.IsConnected(_activeClient.ConnectionId).Returns(false);
        _eventStoreNamespaceStorage.Observers.SaveLastSeenAt(_observerId, Arg.Any<DateTimeOffset>(), _observerKey.EventSequenceId).Returns(false);
        await Wake();
        await _observer.UnsubscribeIfMatchesClient(_client.ConnectionId);
        _recordAfterDeparture = Recorded;
        _departureWrites = _storageStats.Writes;
        await Wake();
        await FinishWake();
    }

    [Fact] void should_write_the_departure() => _departureWrites.ShouldEqual(1);
    [Fact] void should_keep_the_record_until_last_seen_is_saved() => _recordAfterDeparture.ShouldNotBeNull();
    [Fact] void should_remove_the_standby_from_the_kept_record() => (_recordAfterDeparture?.Standbys ?? []).ShouldBeEmpty();
    [Fact] async Task should_not_hand_the_observer_to_the_departed_standby() => (await _observer.IsSubscribed()).ShouldBeFalse();
}
