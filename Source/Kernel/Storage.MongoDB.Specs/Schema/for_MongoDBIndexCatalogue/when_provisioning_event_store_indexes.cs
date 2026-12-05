// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.Sinks;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Schema.for_MongoDBIndexCatalogue;

[Collection(MongoDBCollection.Name)]
public class when_provisioning_event_store_indexes(MongoDBFixture fixture) : given.a_schema_database(fixture)
{
    IReadOnlyList<BsonDocument> _indexes;

    async Task Because()
    {
        var database = _client.GetDatabase($"{_prefix}store");
        foreach (var definition in MongoDBIndexCatalogue.ForEventStore(database)) await definition.Ensure();
        _indexes = await Indexes(database, WellKnownCollectionNames.ProjectionDefinitions);
    }

    [Fact] void should_index_projection_definitions_by_the_stored_read_model_identifier() =>
        _indexes.Single(index => index["name"].AsString == "readModelIdentifier")["key"].AsBsonDocument.ShouldEqual(new BsonDocument("readModel.identifier", 1));
}
