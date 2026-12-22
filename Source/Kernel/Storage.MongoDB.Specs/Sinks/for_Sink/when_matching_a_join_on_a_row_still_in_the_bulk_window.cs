// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Properties;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink;

/// <summary>
/// The joined row is only buffered in the bulk window. The join write flushes the window before it filters, so it would
/// update the row; the match decision must see it too.
/// </summary>
public class when_matching_a_join_on_a_row_still_in_the_bulk_window : given.a_sink_with_gated_bulk_writes
{
    bool _matched;

    async Task Establish()
    {
        _holdFirstFlush = false;
        _collection.FindAsync(
                Arg.Any<FilterDefinition<BsonDocument>>(),
                Arg.Any<FindOptions<BsonDocument, BsonDocument>>(),
                Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(CursorOf(Matches(call.Arg<FilterDefinition<BsonDocument>>()) ? [new BsonDocument("_id", "first")] : [])));
        await _sink.BeginBulk();
        await Apply(_firstKey, 7, 1UL);
    }

    async Task Because() => _matched = await _sink.HasJoinMatch(new PropertyPath("count"), 7);

    [Fact] void should_match_the_buffered_row() => _matched.ShouldBeTrue();

    bool Matches(FilterDefinition<BsonDocument> filter)
    {
        var rendered = filter.Render(new RenderArgs<BsonDocument>(BsonSerializer.SerializerRegistry.GetSerializer<BsonDocument>(), BsonSerializer.SerializerRegistry));
        return rendered.Contains("count") && WrittenValuesFor(_firstKey).Contains(rendered["count"].ToInt32());
    }

    static IAsyncCursor<BsonDocument> CursorOf(BsonDocument[] items)
    {
        var cursor = Substitute.For<IAsyncCursor<BsonDocument>>();
        cursor.Current.Returns(items);
        cursor.MoveNextAsync(Arg.Any<CancellationToken>()).Returns(items.Length > 0, false);
        cursor.MoveNext(Arg.Any<CancellationToken>()).Returns(items.Length > 0, false);
        return cursor;
    }
}
