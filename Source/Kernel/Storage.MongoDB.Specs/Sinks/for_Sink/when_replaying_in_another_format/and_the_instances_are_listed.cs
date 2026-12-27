// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Storage.ReadModels;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_replaying_in_another_format;

public class and_the_instances_are_listed : given.a_replay_that_holds_times_as_text
{
    ReadModelInstances _result;
    ExpandoObject? _queued;

    async Task Establish()
    {
        _primary.CountDocumentsAsync(Arg.Any<FilterDefinition<BsonDocument>>(), Arg.Any<CountOptions>(), Arg.Any<CancellationToken>()).Returns(1L);
        _primary.FindAsync(Arg.Any<FilterDefinition<BsonDocument>>(), Arg.Any<FindOptions<BsonDocument, BsonDocument>>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                var cursor = Substitute.For<IAsyncCursor<BsonDocument>>();
                cursor.Current.Returns([new BsonDocument { { "_id", "first" }, { "count", 7 } }]);
                cursor.MoveNextAsync(Arg.Any<CancellationToken>()).Returns(true, false);
                return Task.FromResult(cursor);
            });
        await _sink.BeginBulk();
        await _sink.ApplyChanges(_firstKey, Changes(1), 1UL);
    }

    async Task Because()
    {
        _result = await _sink.GetInstances();
        _queued = await _sink.FindOrDefault(_firstKey);
    }

    [Fact] void should_list_what_the_read_model_holds() => ((IDictionary<string, object?>)_result.Instances.Single())["count"].ShouldEqual(7);
    [Fact] void should_not_send_what_the_replay_has_queued() => _shadow.DidNotReceive().BulkWriteAsync(Arg.Any<IEnumerable<WriteModel<BsonDocument>>>(), Arg.Any<BulkWriteOptions>(), Arg.Any<CancellationToken>());
    [Fact] void should_keep_what_the_replay_has_queued() => ((IDictionary<string, object?>)_queued!)["count"].ShouldEqual(1);
}
