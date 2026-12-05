// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clients;

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

/// <summary>
/// The first write is not applied; the next health check (the next sweep) retries it, and the record is cleared only then.
/// </summary>
public class and_the_last_seen_write_succeeds_on_a_later_pass : given.a_dormant_client_observer
{
    DateTimeOffset _later;
    bool _keptUntilConfirmed;

    void Establish()
    {
        Append(EventAt(0));
        _connectedClients.IsConnected(Arg.Any<ConnectionId>()).Returns(false);
        _eventStoreNamespaceStorage.Observers.SaveLastSeenAt(_observerId, Arg.Any<DateTimeOffset>(), _observerKey.EventSequenceId).Returns(false);
    }

    async Task Because()
    {
        await Wake();
        _keptUntilConfirmed = _stateStorage.State.DurableSubscription is not null;
        _clock.Advance(TimeSpan.FromMinutes(5));
        _later = _clock.GetUtcNow();
        _eventStoreNamespaceStorage.Observers.SaveLastSeenAt(_observerId, Arg.Any<DateTimeOffset>(), _observerKey.EventSequenceId).Returns(true);
        await _observer.CheckHealth();
    }

    [Fact] void should_have_kept_the_record_until_the_write_was_confirmed() => _keptUntilConfirmed.ShouldBeTrue();
    [Fact] async Task should_retry_the_write_with_the_later_time() => await _eventStoreNamespaceStorage.Observers.Received().SaveLastSeenAt(_observerId, _later, _observerKey.EventSequenceId);
    [Fact] void should_then_clear_the_record() => _stateStorage.State.DurableSubscription.ShouldBeNull();
}
