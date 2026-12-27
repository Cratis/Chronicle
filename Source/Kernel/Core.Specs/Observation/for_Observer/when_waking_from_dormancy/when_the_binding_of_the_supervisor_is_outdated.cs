// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Observation.Supervisors;
using Cratis.Chronicle.Storage.Observation;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

/// <summary>
/// The observer has no record of its own, and the binding its supervisor holds describes an earlier subscription.
/// </summary>
public class when_the_binding_of_the_supervisor_is_outdated : given.a_dormant_client_observer
{
    IObserverSupervisor _observerSupervisor;

    protected override void ConfigureProbes(TestKitSilo silo)
    {
        base.ConfigureProbes(silo);
        _observerSupervisor ??= Substitute.For<IObserverSupervisor>();
        silo.AddProbe(_ => _observerSupervisor);
    }

    void Establish()
    {
        var binding = _stateStorage.State.DurableSubscription! with { AlertLifecycleId = Guid.NewGuid() };
        _observerSupervisor.GetBinding(Arg.Any<EventStoreNamespaceName>()).Returns(Task.FromResult<ObserverDurableSubscription?>(binding));
        _stateStorage.State = _stateStorage.State with { DurableSubscription = null };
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
}
