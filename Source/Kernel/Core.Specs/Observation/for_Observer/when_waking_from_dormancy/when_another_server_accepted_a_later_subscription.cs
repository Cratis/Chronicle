// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

/// <summary>
/// The lifecycle was renewed after the record was taken, so the record is outdated even though it filters nothing.
/// </summary>
public class when_another_server_accepted_a_later_subscription : given.a_dormant_client_observer
{
    void Establish()
    {
        _stateStorage.State = _stateStorage.State with { AlertLifecycleId = Guid.NewGuid() };
        Append(EventAt(0));
    }

    async Task Because()
    {
        await Wake();
        await FinishWake();
    }

    [Fact] async Task should_not_be_subscribed() => (await _observer.IsSubscribed()).ShouldBeFalse();
    [Fact] void should_not_deliver_anything() => _delivered.Count.ShouldEqual(0);
    [Fact] void should_not_move_the_position() => _stateStorage.State.NextEventSequenceNumber.Value.ShouldEqual(0UL);
    [Fact] void should_drop_the_record() => _stateStorage.State.DurableSubscription.ShouldBeNull();
}
