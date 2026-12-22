// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.EventTypes.for_EventTypesStorage;

[Collection(MongoDBCollection.Name)]
public class when_conditionally_replacing_a_schema_with_a_dialect(MongoDBFixture fixture)
    : given.an_event_types_storage(fixture)
{
    const string StoredSchema = """{"$schema":"http://json-schema.org/draft-07/schema#","type":"object","properties":{"name":{"type":"string"}}}""";
    const string WithAddedProperty = """{"$schema":"http://json-schema.org/draft-07/schema#","type":"object","properties":{"name":{"type":"string"},"added":{"type":"string","default":"none"}}}""";
    const string FromAnotherClient = """{"$schema":"http://json-schema.org/draft-07/schema#","type":"object","properties":{"name":{"type":"string"},"other":{"type":"integer"}}}""";

    bool _replaced;
    bool _replacedAfterAnotherChange;
    BsonDocument _stored;

    async Task Because()
    {
        await RegisterGeneration(EventTypeGeneration.First, StoredSchema);

        // Both replacements expect the first schema, so the second one meets a schema that has changed since it was read.
        var expected = await JsonSchema.FromJsonAsync(StoredSchema);
        _replaced = await _storage.TryReplaceSchema(_eventTypeId, EventTypeGeneration.First, expected, await JsonSchema.FromJsonAsync(WithAddedProperty));
        _replacedAfterAnotherChange = await _storage.TryReplaceSchema(_eventTypeId, EventTypeGeneration.First, expected, await JsonSchema.FromJsonAsync(FromAnotherClient));
        _stored = await _storedDocuments.Find(Builders<BsonDocument>.Filter.Empty).FirstAsync();
    }

    [Fact] void should_replace_the_schema() => _replaced.ShouldBeTrue();
    [Fact] void should_refuse_to_replace_a_schema_that_has_changed() => _replacedAfterAnotherChange.ShouldBeFalse();
    [Fact] void should_store_the_first_replacement() => _stored["schemas"][EventTypeGeneration.First.ToString()].AsBsonDocument.ShouldEqual(BsonDocument.Parse(WithAddedProperty));
}
