// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Projections;

namespace Cratis.Chronicle.Observation.for_Observer.when_subscribing_again_from_another_silo;

/// <summary>
/// Every silo reconciles the projections it knows, so the address given here is often the one of another silo.
/// </summary>
public class and_the_collapsing_projection_is_reconciled : given.an_observer_and_two_silos
{
    async Task Establish() => await _observer.Subscribe<ICollapsingProjectionObserverSubscriber>(ObserverType.Projection, [event_type], _firstSilo);

    async Task Because()
    {
        await _observer.ReconcileSubscription<ICollapsingProjectionObserverSubscriber>(ObserverType.Projection, [event_type], _secondSilo, false);
        _address = (await _observer.GetSubscription()).SiloAddress;
    }

    [Fact] void should_keep_the_address_of_the_first_subscription() => _address.ShouldEqual(_firstSilo);
}
