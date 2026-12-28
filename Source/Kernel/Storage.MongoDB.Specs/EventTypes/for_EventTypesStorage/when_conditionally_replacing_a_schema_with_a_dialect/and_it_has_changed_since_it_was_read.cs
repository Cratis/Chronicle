// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.EventTypes.for_EventTypesStorage.when_conditionally_replacing_a_schema_with_a_dialect;

[Collection(MongoDBCollection.Name)]
public class and_it_has_changed_since_it_was_read(MongoDBFixture fixture)
    : given.an_event_types_storage(fixture)
{
    const string SchemaWhenRead = """{"$schema":"http://json-schema.org/draft-07/schema#","type":"object","properties":{"name":{"type":"string"}}}""";
    const string StoredSchema = """{"$schema":"http://json-schema.org/draft-07/schema#","type":"object","properties":{"name":{"type":"string"},"other":{"type":"integer"}}}""";
    const string WithAddedProperty = """{"$schema":"http://json-schema.org/draft-07/schema#","type":"object","properties":{"name":{"type":"string"},"added":{"type":"string","default":"none"}}}""";

    JsonSchema _expected;
    JsonSchema _replacement;
    bool _replaced;

    async Task Establish()
    {
        await RegisterGeneration(EventTypeGeneration.First, StoredSchema);
        _expected = await JsonSchema.FromJsonAsync(SchemaWhenRead);
        _replacement = await JsonSchema.FromJsonAsync(WithAddedProperty);
    }

    async Task Because() => _replaced = await _storage.TryReplaceSchema(_eventTypeId, EventTypeGeneration.First, _expected, _replacement);

    [Fact] void should_refuse_to_replace_the_schema() => _replaced.ShouldBeFalse();

    [Fact]
    async Task should_keep_the_stored_schema()
    {
        var stored = await _storedDocuments.Find(Builders<BsonDocument>.Filter.Empty).FirstAsync();
        stored["schemas"][EventTypeGeneration.First.ToString()].AsBsonDocument.ShouldEqual(BsonDocument.Parse(StoredSchema));
    }
}
