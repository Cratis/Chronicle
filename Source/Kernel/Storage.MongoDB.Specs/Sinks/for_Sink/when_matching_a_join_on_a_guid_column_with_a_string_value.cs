// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink;

public class when_matching_a_join_on_a_guid_column_with_a_string_value : given.a_sink_observing_a_container
{
    record LinkedModel(Guid Id, Guid LinkId);

    static readonly Guid _linkId = Guid.NewGuid();
    bool _matched;
    bool _unknownMatched;

    void Establish()
    {
        _readModel.Schemas[ReadModelGeneration.First] = JsonSchema.FromType<LinkedModel>();
        _converter = new MongoDBConverter(_expandoObjectConverter, new TypeFormats(), _readModel, Substitute.For<Microsoft.Extensions.Logging.ILogger<MongoDBConverter>>());
        _sink = new Sink(_readModel, _converter, _collections, _changesetConverter, _expandoObjectConverter, _changeStreams);

        // Only a comparand stored the way the Guid column stores it (BinData) finds the row, as in the database.
        _collection.FindAsync(
                Arg.Any<FilterDefinition<BsonDocument>>(),
                Arg.Any<FindOptions<BsonDocument, BsonDocument>>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var filter = call.Arg<FilterDefinition<BsonDocument>>().Render(new RenderArgs<BsonDocument>(BsonSerializer.SerializerRegistry.GetSerializer<BsonDocument>(), BsonSerializer.SerializerRegistry));
                var stored = filter.Contains("linkId") && filter["linkId"].IsBsonBinaryData && filter["linkId"].AsGuid == _linkId;
                return Task.FromResult(CursorOf(stored ? new[] { new BsonDocument(new BsonElement("_id", new BsonBinaryData(Guid.NewGuid(), GuidRepresentation.Standard))) } : []));
            });
    }

    async Task Because()
    {
        _matched = await _sink.HasJoinMatch(new PropertyPath("linkId"), _linkId.ToString());
        _unknownMatched = await _sink.HasJoinMatch(new PropertyPath("linkId"), Guid.NewGuid().ToString());
    }

    [Fact] void should_match_the_row_through_the_converted_comparand() => _matched.ShouldBeTrue();
    [Fact] void should_not_match_a_value_no_row_holds() => _unknownMatched.ShouldBeFalse();

    static IAsyncCursor<BsonDocument> CursorOf(BsonDocument[] items)
    {
        var cursor = Substitute.For<IAsyncCursor<BsonDocument>>();
        cursor.Current.Returns(items);
        cursor.MoveNextAsync(Arg.Any<CancellationToken>()).Returns(items.Length > 0, false);
        cursor.MoveNext(Arg.Any<CancellationToken>()).Returns(items.Length > 0, false);
        return cursor;
    }
}
