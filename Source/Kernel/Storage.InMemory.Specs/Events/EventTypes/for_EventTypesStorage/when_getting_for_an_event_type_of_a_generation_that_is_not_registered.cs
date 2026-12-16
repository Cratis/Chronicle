// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;

namespace Cratis.Chronicle.Storage.InMemory.Events.EventTypes.for_EventTypesStorage;

public class when_getting_for_an_event_type_of_a_generation_that_is_not_registered : given.an_event_type_with_two_generations
{
    static readonly EventType _unregistered_generation = new("some-event", new EventTypeGeneration(7));
    IEnumerable<EventTypeSchema> _schemas;

    async Task Because() => _schemas = await _storage.GetFor([_unregistered_generation]);

    [Fact] void should_not_substitute_another_generations_schema() => _schemas.ShouldBeEmpty();
}
