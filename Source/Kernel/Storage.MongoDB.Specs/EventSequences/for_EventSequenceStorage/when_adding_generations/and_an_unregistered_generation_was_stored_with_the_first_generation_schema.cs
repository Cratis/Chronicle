// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.EventTypes;

namespace Cratis.Chronicle.Storage.MongoDB.EventSequences.for_EventSequenceStorage.when_adding_generations;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class and_an_unregistered_generation_was_stored_with_the_first_generation_schema(ReplicaSetMongoDBFixture fixture) : given.a_replica_set_event_sequence_storage(fixture)
{
    static readonly EventTypeGeneration _unregistered = new(2);
    StoredEventGenerations _observed;
    GenerationToAdd _addition;
    bool _added;

    async Task Establish()
    {
        var schema = await JsonSchema.FromJsonAsync("""{"type":"object","properties":{"amount":{"type":"number","format":"decimal"}}}""");
        var converter = new Json.ExpandoObjectConverter(new TypeFormats());
        _expandoObjectConverter.ToJsonObject(Arg.Any<ExpandoObject>(), Arg.Any<JsonSchema>())
            .Returns(call => converter.ToJsonObject(call.Arg<ExpandoObject>(), call.Arg<JsonSchema>()));

        // Before exact generation lookup, an unregistered generation was serialized with the first generation's schema.
        _eventTypesStorage.GetFor(Arg.Any<EventTypeId>(), Arg.Any<EventTypeGeneration?>())
            .Returns(new EventTypeSchema(_eventType, EventTypeOwner.Client, EventTypeSource.Code, schema));
        dynamic content = new ExpandoObject();
        content.amount = 193.58m;
        var entry = EventAt(0, new EventType(_eventType.Id, _unregistered)) with
        {
            GenerationalContent = new Dictionary<EventTypeGeneration, ExpandoObject> { [_unregistered] = content }
        };
        (await _storage.AppendMany([entry])).IsSuccess.ShouldBeTrue();

        _eventTypesStorage.GetFor(Arg.Any<EventTypeId>(), Arg.Is<EventTypeGeneration?>(_ => _ == _unregistered))
            .Returns(Task.FromException<EventTypeSchema>(new MissingEventSchemaForEventType("store", _eventType.Id, _unregistered)));
        _observed = (await _storage.GetStoredGenerations(0))!;
        _addition = new(EventTypeGeneration.First, (ExpandoObject)content, "added-hash", new(_unregistered, true, new("migration-version")));
    }

    async Task Because() => _added = await _storage.TryAddGenerations(_observed, [_addition]);

    [Fact] void should_match_the_content_stored_before_the_upgrade() => _added.ShouldBeTrue();
}
