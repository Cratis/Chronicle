// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Projections;

namespace Cratis.Chronicle.Observation.for_Observer.when_subscribing_again_from_another_silo;

/// <summary>
/// The address is part of the key of the one activation that serves a collapsing projection, so a new address would start a
/// second activation while a delivery to the first is still running.
/// </summary>
public class and_the_projection_collapses_event_sources : given.an_observer_and_two_silos
{
    async Task Establish() => await _observer.Subscribe<ICollapsingProjectionObserverSubscriber>(ObserverType.Projection, [event_type], _firstSilo);

    async Task Because()
    {
        await _observer.Subscribe<ICollapsingProjectionObserverSubscriber>(ObserverType.Projection, [event_type], _secondSilo);
        _address = (await _observer.GetSubscription()).SiloAddress;
    }

    [Fact] void should_keep_the_address_of_the_first_subscription() => _address.ShouldEqual(_firstSilo);
}
