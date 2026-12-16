// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Storage.EventTypes;

namespace Cratis.Chronicle.EventTypes.for_EventTypeSchemaCache.when_reading_schema_json;

public class for_an_unregistered_generation : given.a_schema_cache
{
    string _schema;

    void Establish() => _eventTypesStorage.GetFor(_eventTypeId, _secondGeneration)
        .Returns(Task.FromException<EventTypeSchema>(new MissingEventSchemaForEventType(_eventStore, _eventTypeId, _secondGeneration)));

    void Because() => _schema = _cache.GetSchemaJsonFor(_eventStore, _eventTypeId, _secondGeneration);

    [Fact] void should_send_an_empty_schema() => _schema.ShouldEqual("{}");
}
