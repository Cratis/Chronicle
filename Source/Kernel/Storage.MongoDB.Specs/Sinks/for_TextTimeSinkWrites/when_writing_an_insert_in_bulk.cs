// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_TextTimeSinkWrites;

public class when_writing_an_insert_in_bulk : given.a_text_time_container_collection
{
    Exception _error;

    async Task Because() => _error = await Catch.Exception(() =>
        _writes.BulkWrite(_collection, [new InsertOneModel<BsonDocument>(new BsonDocument("_id", "one"))], CancellationToken.None));

    [Fact] void should_refuse_it() => _error.ShouldBeOfExactType<WriteNotSupportedInTextTimeContainer>();
    [Fact] void should_send_nothing() => _collection.DidNotReceive().BulkWriteAsync(Arg.Any<IEnumerable<WriteModel<BsonDocument>>>(), Arg.Any<BulkWriteOptions>(), Arg.Any<CancellationToken>());
}
