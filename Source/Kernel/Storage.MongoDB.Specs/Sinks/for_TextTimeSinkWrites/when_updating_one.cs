// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_TextTimeSinkWrites;

public class when_updating_one : given.a_text_time_container_collection
{
    void Establish() => _collection
        .UpdateOneAsync(Arg.Any<FilterDefinition<BsonDocument>>(), Arg.Any<UpdateDefinition<BsonDocument>>(), Arg.Any<UpdateOptions>(), Arg.Any<CancellationToken>())
        .Returns(call =>
        {
            Record(call.Arg<UpdateOptions>());
            return Task.FromResult<UpdateResult>(new UpdateResult.Acknowledged(1, 1, null));
        });

    Task Because() => _writes.UpdateOne(_collection, new BsonDocument("_id", "one"), Update, new UpdateOptions { IsUpsert = true });

    [Fact] void should_hint_the_container_index_and_bypass_the_validator() => _sent.ShouldContainOnly((TextTimeContainer.IndexName, (bool?)true));
}
