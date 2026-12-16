// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.EventTypes;

namespace Cratis.Chronicle.Storage.InMemory.Events.EventTypes.for_EventTypesStorage;

public class when_getting_a_schema_for_an_unregistered_generation : given.an_event_type_with_two_generations
{
    Exception _error;

    async Task Because() => _error = await Catch.Exception(() => _storage.GetFor(first_generation.Id, 7));

    [Fact] void should_fail_to_resolve_the_schema() => _error.ShouldBeOfExactType<MissingEventSchemaForEventType>();
}
