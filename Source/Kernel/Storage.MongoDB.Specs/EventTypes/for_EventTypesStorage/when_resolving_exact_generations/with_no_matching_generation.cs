// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventTypes;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.EventTypes.for_EventTypesStorage.when_resolving_exact_generations;

public class with_no_matching_generation : given.a_mocked_event_types_storage
{
    void Establish() => _eventTypesInDatabase.Add(new(
        _eventTypeId,
        EventTypeOwner.Client,
        EventTypeSource.Code,
        false,
        new Dictionary<string, BsonDocument> { ["2"] = BsonDocument.Parse("""{"type":"object","description":"second"}""") }));

    [Theory]
    [InlineData(1U)]
    [InlineData(3U)]
    async Task should_report_the_generation_missing(uint generation)
    {
        var exception = await Catch.Exception(() => _storage.GetFor(_eventTypeId, generation));

        exception.ShouldBeOfExactType<MissingEventSchemaForEventType>();
    }

    [Theory]
    [InlineData(2U, 2U)]
    [InlineData(null, 1U)]
    async Task should_resolve_a_stored_generation_or_the_legacy_fallback(uint? requestedGeneration, uint resolvedGeneration)
    {
        var schema = await _storage.GetFor(_eventTypeId, requestedGeneration is uint generation ? new EventTypeGeneration(generation) : null);

        schema.Type.Generation.ShouldEqual(new EventTypeGeneration(resolvedGeneration));
        schema.Schema.Description.ShouldEqual("second");
    }
}
