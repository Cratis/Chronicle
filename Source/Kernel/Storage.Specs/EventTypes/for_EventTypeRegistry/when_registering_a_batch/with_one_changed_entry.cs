// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Storage.EventTypes.for_EventTypeRegistry.given;

namespace Cratis.Chronicle.Storage.EventTypes.for_EventTypeRegistry.when_registering_a_batch;

public class with_one_changed_entry : a_registry
{
    IEnumerable<EventTypeId> _mutated;
    EventTypeSchema _newGeneration;
    EventTypeDefinition _storedDefinition;

    Task Establish() => _registry.GetLatestForAllEventTypes();

    async Task Because()
    {
        _mutated = await _registry.Register(
        [
            new(new(_eventTypeId, EventTypeOwner.Client, false, [new(2, PlainEventTypesStorage.SchemaFor("second"))], []), EventTypeSource.Code),
            new(new(_otherEventTypeId, EventTypeOwner.Client, false, [new(1, PlainEventTypesStorage.SchemaFor("other"))], []), EventTypeSource.Code),
            new(new(_eventTypeId, EventTypeOwner.Client, false, [new(3, PlainEventTypesStorage.SchemaFor("third"))], []), EventTypeSource.Code)
        ]);
        _newGeneration = await _registry.GetFor(_eventTypeId, 3);
        _storedDefinition = await _registry.GetDefinition(_eventTypeId);
    }

    [Fact] void should_forward_only_the_group_that_changed() => _storage.LastBatchIds.ShouldEqual(_eventTypeId, _eventTypeId);
    [Fact] void should_report_only_the_changed_event_type() => _mutated.ShouldContainOnly(_eventTypeId);
    [Fact] void should_resolve_the_new_generation_immediately() => _newGeneration.Schema.Description.ShouldEqual("third");
    [Fact] void should_refresh_the_cached_definition() => _storedDefinition.Generations.Select(_ => _.Generation.Value).ShouldEqual([1u, 2u, 3u]);
}
