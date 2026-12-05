// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_activating_with_a_cursor_ahead_of_the_tail;

public class and_a_client_subscribes : given.an_observer_with_a_persisted_cursor
{
    async Task Because() => await _observer.SubscribeToAllEvents<NullObserverSubscriber>(ObserverType.External, SiloAddress.Zero, "subscription");

    [Fact] async Task should_stay_quarantined() => (await _observer.IsObserverQuarantined()).ShouldBeTrue();
    [Fact] void should_keep_the_persisted_cursor() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)101UL);
}
