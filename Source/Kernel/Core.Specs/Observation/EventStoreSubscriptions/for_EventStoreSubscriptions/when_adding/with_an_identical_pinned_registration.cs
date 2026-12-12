// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_adding;

public class with_an_identical_pinned_registration : given.a_pinned_registration
{
    void Establish() => _existing = Existing(EventGenerationDelivery.Pinned, 3);
    async Task Because() => await _service.Add(_request);
    [Fact] void should_record_the_registration_again() => RegistrationEvents().ShouldEqual(1);
    [Fact] void should_register_the_same_pins_again() => _manager.Received(1).Add(Arg.Is<Concepts.Observation.EventStoreSubscriptions.EventStoreSubscriptionDefinition>(definition => definition.EventTypes.Single() == new Concepts.Events.EventType(definition.EventTypes.Single().Id, 3)));
    [Fact] void should_reactivate_with_the_existing_definition() => _manager.Received(1).SourceEventStoreAdded(new EventStoreName("source"));
}
