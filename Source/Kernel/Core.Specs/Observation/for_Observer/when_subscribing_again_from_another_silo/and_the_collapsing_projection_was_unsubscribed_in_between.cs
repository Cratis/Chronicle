// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Projections;

namespace Cratis.Chronicle.Observation.for_Observer.when_subscribing_again_from_another_silo;

/// <summary>
/// A delivery can still be running when the projection is unsubscribed, so the address outlives the subscription.
/// </summary>
public class and_the_collapsing_projection_was_unsubscribed_in_between : given.an_observer_and_two_silos
{
    async Task Establish()
    {
        await _observer.Subscribe<ICollapsingProjectionObserverSubscriber>(ObserverType.Projection, [event_type], _firstSilo);
        await _observer.Unsubscribe();
    }

    async Task Because()
    {
        await _observer.Subscribe<ICollapsingProjectionObserverSubscriber>(ObserverType.Projection, [event_type], _secondSilo);
        _address = (await _observer.GetSubscription()).SiloAddress;
    }

    [Fact] void should_keep_the_address_of_the_first_subscription() => _address.ShouldEqual(_firstSilo);
}
