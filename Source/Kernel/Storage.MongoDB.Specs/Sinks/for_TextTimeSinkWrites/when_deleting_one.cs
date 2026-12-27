// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_TextTimeSinkWrites;

public class when_deleting_one : given.a_text_time_container_collection
{
    readonly List<BsonValue> _hints = [];

    void Establish() => _collection
        .DeleteOneAsync(Arg.Any<FilterDefinition<BsonDocument>>(), Arg.Any<DeleteOptions>(), Arg.Any<CancellationToken>())
        .Returns(call =>
        {
            _hints.Add(call.Arg<DeleteOptions>().Hint);
            return Task.FromResult<DeleteResult>(new DeleteResult.Acknowledged(1));
        });

    Task Because() => _writes.DeleteOne(_collection, new BsonDocument("_id", "one"));

    [Fact] void should_hint_the_container_index() => _hints.ShouldContainOnly((BsonValue)TextTimeContainer.IndexName);
}
