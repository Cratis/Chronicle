// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

/// <summary>
/// The activation ends between the wake and the turn that hands the observer over: the next one finds the standby and promotes it.
/// </summary>
/// <param name="reason">Why the activation ends.</param>
public abstract class when_an_activation_ends_before_a_standby_takes_over(DeactivationReasonCode reason) : given.a_woken_observer_that_stopped_before_a_standby_took_over
{
    ObserverSubscription _subscription;

    async Task Because()
    {
        await WakeAndStop(reason);
        await Wake();
        await FinishWake();
        _subscription = await _observer.GetSubscription();
    }

    [Fact] public void should_keep_the_standby_in_storage() => (_leftInStorage.DurableSubscription?.Standbys ?? []).Select(standby => standby.ConnectionId).ShouldContainOnly(_client.ConnectionId.Value);
    [Fact] public void should_hand_the_observer_to_the_standby() => _subscription.Targets.Select(target => target.ConnectedClient!.ConnectionId).ShouldContainOnly(_client.ConnectionId);
    [Fact] public void should_record_the_standby_as_the_target() => _stateStorage.State.DurableSubscription!.Targets.Select(target => target.ConnectionId).ShouldContainOnly(_client.ConnectionId.Value);
    [Fact] public void should_have_no_standby_left() => (_stateStorage.State.DurableSubscription!.Standbys ?? []).ShouldBeEmpty();
}
