// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_replaying_in_another_format;

public class and_an_instance_is_removed_from_a_missing_read_model : for_Sink.given.a_sink_choosing_its_time_mode
{
    IsolatedReplaceResult _result;

    protected override TimeOfDayFormat Requested => TimeOfDayFormat.Text;

    void Establish()
    {
        _primary.DeleteOneAsync(Arg.Any<FilterDefinition<BsonDocument>>(), Arg.Any<DeleteOptions>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<DeleteResult>(new DeleteResult.Acknowledged(0)));
        _primary.FindAsync(Arg.Any<FilterDefinition<BsonDocument>>(), Arg.Any<FindOptions<BsonDocument, BsonDocument>>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                var cursor = Substitute.For<IAsyncCursor<BsonDocument>>();
                cursor.MoveNextAsync(Arg.Any<CancellationToken>()).Returns(false);
                return Task.FromResult(cursor);
            });
        _collections.ResumeValidatedReplay();
    }

    async Task Because() => _result = await _sink.ReplaceIsolated(_firstKey, null, 42UL);

    [Fact] void should_be_removed() => _result.ShouldEqual(IsolatedReplaceResult.Removed);
    [Fact] void should_not_create_the_read_model() => FormatIn(Primary).ShouldBeNull();
}
