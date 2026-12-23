// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Reactors.Clients;

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

/// <summary>
/// The client registers again with the subscription the observer already has, which routes nothing or routes by itself. Either way
/// the gap is caught up with once.
/// </summary>
public class when_the_same_client_subscribes_before_the_woken_observer_is_routed : given.a_dormant_client_observer
{
    protected override int ResumeMaxEvents => 1;

    void Establish() => Append(EventAt(0), EventAt(1));

    async Task Because()
    {
        await Wake();
        await _observer.Subscribe<IReactorObserverSubscriber>(ObserverType.Reactor, [event_type], SiloAddress.Zero, _client);
        await FinishWake();
    }

    [Fact] void should_ask_for_one_catch_up() => CatchUpsStarted.ShouldEqual(1);
    [Fact] void should_not_deliver_past_the_gap() => _delivered.Count.ShouldEqual(0);
    [Fact] async Task should_stay_subscribed() => (await _observer.IsSubscribed()).ShouldBeTrue();
}
