// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_ownership_moves;

public class and_the_definition_already_moved_but_state_is_still_owned_by_the_inbox : given.a_live_observer_with_guarded_state
{
    protected override ObserverKey _observerKey => new(_observerId, "orders", EventStoreNamespaceName.NotSet, EventSequenceId.Log);

    async Task Establish()
    {
        _storedDefinition = _storedDefinition with { EventSequenceId = EventSequenceId.Log };
        _definitionStorage.State = _storedDefinition;
        await _guarded.ClaimOwnership(_observerId, (EventSequenceId)"inbox-orders");
        _eventSequence.GetTailSequenceNumber().Returns((EventSequenceNumber)100UL);
    }

    async Task Because() => await _observer.SubscribeToAllEvents<NullObserverSubscriber>(ObserverType.Reactor, SiloAddress.Zero);

    [Fact] async Task should_start_at_the_tail() => (await _guarded.Get(_observerId)).NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)101UL);
}
