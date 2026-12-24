// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_getting_the_last_handled_position;

[Collection(MongoDBCollection.Name)]
public class and_a_pending_write_for_another_key_fails(MongoDBFixture fixture) : Cratis.Chronicle.Storage.Sinks.for_ISink.given.an_accumulating_read_model<MongoSinkHarness>
{
    MongoSinkHarness _mongo;
    Exception _exception;
    FailedPartition[] _failures;

    static readonly Key _failingKey = new("failing", ArrayIndexers.NoIndexers);

    protected override MongoSinkHarness CreateHarness() => _mongo = new() { Fixture = fixture };

    async Task Establish()
    {
        // A unique index on the count makes the write repeating an existing count fail on the server.
        var collection = _mongo.Database.GetCollection<BsonDocument>(ContainerName);
        await collection.Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("count"), new CreateIndexOptions { Unique = true }));
        await collection.InsertOneAsync(new BsonDocument { { "_id", "existing" }, { "count", 2 } });
        await _sink.BeginBulk();
        await _sink.FlushBulk();
        await _sink.ApplyChanges(_key, ChangesetSettingCountTo(1), 42UL);
        await _sink.ApplyChanges(_failingKey, ChangesetSettingCountTo(2), 43UL);
    }

    async Task Because()
    {
        _exception = await Catch.Exception(() => _sink.GetLastHandledPosition(_key));
        _failures = [.. await _sink.EndBulk()];
    }

    [Fact] public void should_not_answer() => _exception.ShouldBeOfExactType<BulkWindowHasFailedWrites>();
    [Fact] public void should_leave_exactly_that_failure_for_ending_the_window() => _failures.Select(_ => _.EventSourceId).ShouldContainOnly(_failingKey);
}
