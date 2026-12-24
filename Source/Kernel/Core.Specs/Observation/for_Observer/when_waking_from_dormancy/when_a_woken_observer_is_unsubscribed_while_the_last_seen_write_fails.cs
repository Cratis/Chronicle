// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

/// <summary>
/// The observer is unsubscribed before a standby takes over, while the time it was last seen cannot be stored: the record
/// stays until it can, but the standby is given up, so the next activation does not hand the observer over.
/// </summary>
public class when_a_woken_observer_is_unsubscribed_while_the_last_seen_write_fails : given.a_woken_observer_that_stopped_before_a_standby_took_over
{
    async Task Because()
    {
        _eventStoreNamespaceStorage.Observers.SaveLastSeenAt(_observerId, Arg.Any<DateTimeOffset>(), _observerKey.EventSequenceId).Returns(false);
        await Wake();
        await _observer.Unsubscribe();
        _leftInStorage = _stateStorage.State;
        await Wake();
        await FinishWake();
    }

    [Fact] void should_keep_the_record_in_storage() => _leftInStorage.DurableSubscription.ShouldNotBeNull();
    [Fact] void should_give_up_the_standby() => (_leftInStorage.DurableSubscription?.Standbys ?? []).ShouldBeEmpty();
    [Fact] async Task should_not_be_subscribed() => (await _observer.IsSubscribed()).ShouldBeFalse();
}
