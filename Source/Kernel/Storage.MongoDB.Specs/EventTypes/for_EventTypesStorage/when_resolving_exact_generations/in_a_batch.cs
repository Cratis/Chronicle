// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Storage.EventTypes;
using MongoDB.Bson;
using MongoEventType = Cratis.Chronicle.Storage.MongoDB.Events.EventTypes.EventType;

namespace Cratis.Chronicle.Storage.MongoDB.EventTypes.for_EventTypesStorage.when_resolving_exact_generations;

public class in_a_batch : given.a_mocked_event_types_storage
{
    static readonly EventTypeGeneration _thirdGeneration = new(3);
    IEnumerable<EventTypeSchema> _beforeRegistration;
    IEnumerable<EventTypeSchema> _afterRegistration;

    void Establish() => _eventTypesInDatabase.Add(Stored(_secondGeneration));

    async Task Because()
    {
        using var registry = new EventTypeRegistry(_storage);
        EventType[] requested = [new(_eventTypeId, _secondGeneration), new(_eventTypeId, _thirdGeneration)];

        _beforeRegistration = await registry.GetFor(requested);
        _eventTypesInDatabase[0] = Stored(_secondGeneration, _thirdGeneration);
        registry.Invalidate(_eventTypeId);
        _afterRegistration = await registry.GetFor(requested);
    }

    [Fact] void should_only_return_the_stored_generation() => _beforeRegistration.Select(_ => _.Type.Generation).ShouldEqual(new[] { _secondGeneration });

    [Fact] void should_resolve_the_newly_registered_generation() => _afterRegistration.Select(_ => _.Type.Generation).ShouldEqual(new[] { _secondGeneration, _thirdGeneration });

    static MongoEventType Stored(params EventTypeGeneration[] generations) => new(
        _eventTypeId,
        EventTypeOwner.Client,
        EventTypeSource.Code,
        false,
        generations.ToDictionary(_ => _.ToString(), _ => new BsonDocument("type", "object")));
}
