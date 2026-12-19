// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;

namespace Cratis.Chronicle.Events.for_EventTypesStorageExtensions.when_ensuring_schemas_for_events;

public class and_loading_the_type_definition_fails : given.an_event_type_stored_at_two_generations
{
    readonly Exception _expected = new TimeoutException("Event type storage is unavailable");
    readonly Dictionary<EventType, EventTypeSchema> _schemas = [];
    EventType _retired = new("a-retired-event", EventTypeGeneration.First);
    Exception? _actual;

    void Establish() => _eventTypes.GetDefinition(_retired.Id).Returns(_ => Task.FromException<EventTypeDefinition>(_expected));

    async Task Because()
    {
        try
        {
            await _eventTypes.EnsureSchemasFor(_schemas, [EventStoredAt(_retired)]);
        }
        catch (Exception exception)
        {
            _actual = exception;
        }
    }

    [Fact] void should_propagate_the_storage_failure() => _actual.ShouldBeSame(_expected);
}
