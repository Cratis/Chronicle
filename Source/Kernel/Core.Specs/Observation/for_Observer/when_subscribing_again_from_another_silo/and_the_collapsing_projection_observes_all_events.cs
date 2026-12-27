// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Projections;

namespace Cratis.Chronicle.Observation.for_Observer.when_subscribing_again_from_another_silo;

/// <summary>
/// A collapsing projection that observes all events is set up on its own path, which has to keep the address as well.
/// </summary>
public class and_the_collapsing_projection_observes_all_events : given.an_observer_and_two_silos
{
    async Task Establish() => await _observer.SubscribeToAllEvents<ICollapsingProjectionObserverSubscriber>(ObserverType.Projection, _firstSilo);

    async Task Because()
    {
        await _observer.SubscribeToAllEvents<ICollapsingProjectionObserverSubscriber>(ObserverType.Projection, _secondSilo);
        _address = (await _observer.GetSubscription()).SiloAddress;
    }

    [Fact] void should_keep_the_address_of_the_first_subscription() => _address.ShouldEqual(_firstSilo);
}
