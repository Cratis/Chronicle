// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ReadModelChangeStreams.when_watching_a_container;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class and_claims_and_a_value_change(ReplicaSetMongoDBFixture fixture) : given.a_watched_container(fixture.ConnectionString, hideClaims: true)
{
    string[] _operations;

    async Task Because()
    {
        var rows = _database.GetCollection<BsonDocument>(ContainerName);
        await rows.UpdateOneAsync(new BsonDocument("_id", "existing"), Builders<BsonDocument>.Update.AddToSet("__claims", "claim").Set("count", 1));
        await InsertMarker();
        _operations = await OperationsUpToTheMarker();
    }

    [Fact] void should_report_only_visible_changes() => _operations.ShouldEqual(["update", "insert"]);
}
