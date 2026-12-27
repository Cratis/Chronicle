// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Projections;

namespace Cratis.Chronicle.Observation.for_Observer.when_subscribing_again_from_another_silo;

/// <summary>
/// A projection keyed by event source is guarded by its read model watermark and keeps taking the address it is given.
/// </summary>
public class and_the_projection_is_keyed_by_event_source : given.an_observer_and_two_silos
{
    async Task Establish() => await _observer.Subscribe<IProjectionObserverSubscriber>(ObserverType.Projection, [event_type], _firstSilo);

    async Task Because()
    {
        await _observer.Subscribe<IProjectionObserverSubscriber>(ObserverType.Projection, [event_type], _secondSilo);
        _address = (await _observer.GetSubscription()).SiloAddress;
    }

    [Fact] void should_take_the_address_of_the_last_subscription() => _address.ShouldEqual(_secondSilo);
}
