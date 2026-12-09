// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_replaying_with_a_colliding_read_model;

[Collection(MongoDBCollection.Name)]
public class and_a_fresh_replay_begins(MongoDBFixture fixture) : given.a_read_model_whose_replay_shadow_is_another_read_models_collection(fixture)
{
    [Fact]
    public async Task should_refuse_to_clear_or_write_into_the_victim()
    {
        var error = await Catch.Exception(() => Collections.BeginReplay(Context));
        await Collections.GetCollection().ReplaceOneAsync(Builders<BsonDocument>.Filter.Eq("_id", "order"), Document("after"));

        error.ShouldBeOfExactType<SinkCollectionOperationRefused>();
        (await VersionIn(Victim)).ShouldEqual("victim");
        (await VersionIn(Primary)).ShouldEqual("after");
    }
}
