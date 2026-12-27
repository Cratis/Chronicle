// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_TextTimeSinkWrites.given;

public class a_text_time_container_collection : Specification
{
    private protected TextTimeSinkWrites _writes;
    protected IMongoCollection<BsonDocument> _collection;
    protected List<(string Hint, bool? Bypass)> _sent = [];

    /// <summary>
    /// The identifiers of the documents a join matches, read each time the matches are looked up.
    /// </summary>
    protected List<string> _matches = ["one"];

    /// <summary>
    /// The options of each lookup of the matches.
    /// </summary>
    protected List<FindOptions<BsonDocument, BsonDocument>> _lookups = [];

    /// <summary>
    /// The filter of each update of many documents.
    /// </summary>
    protected List<BsonDocument> _filters = [];

    /// <summary>
    /// Called with the number of each update of many documents, before it is answered.
    /// </summary>
    protected Action<int> _onUpdate = static _ => { };

    protected static UpdateDefinition<BsonDocument> Update => new BsonDocument("$set", new BsonDocument("name", "joined"));

    void Establish()
    {
        _writes = new();
        _collection = Substitute.For<IMongoCollection<BsonDocument>>();
        _collection.CollectionNamespace.Returns(new CollectionNamespace("database", "things"));
        _collection.WithReadPreference(ReadPreference.Primary).Returns(_collection);
        _collection.WithReadConcern(ReadConcern.Local).Returns(_collection);
        _collection.FindAsync(Arg.Any<FilterDefinition<BsonDocument>>(), Arg.Any<FindOptions<BsonDocument, BsonDocument>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _lookups.Add(call.Arg<FindOptions<BsonDocument, BsonDocument>>());
                return Task.FromResult(Cursor(_matches.Select(id => new BsonDocument("_id", id)).ToArray()));
            });
        _collection.UpdateManyAsync(Arg.Any<FilterDefinition<BsonDocument>>(), Arg.Any<UpdateDefinition<BsonDocument>>(), Arg.Any<UpdateOptions>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                Record(call.Arg<UpdateOptions>());
                var filter = Rendered(call.Arg<FilterDefinition<BsonDocument>>());
                _filters.Add(filter);
                _onUpdate(_filters.Count);
                var count = IdentifiersIn(filter).Length;
                return Task.FromResult<UpdateResult>(new UpdateResult.Acknowledged(count, count, null));
            });
    }

    protected static string[] IdentifiersIn(BsonDocument filter) =>
        filter.TryGetValue("_id", out var id) && id is BsonDocument condition && condition.TryGetValue("$in", out var identifiers)
            ? identifiers.AsBsonArray.Select(_ => _.AsString).ToArray()
            : [];

    protected static BsonDocument Rendered(FilterDefinition<BsonDocument> filter) =>
        filter.Render(new RenderArgs<BsonDocument>(BsonDocumentSerializer.Instance, BsonSerializer.SerializerRegistry));

    protected Task<UpdateResult> Join() =>
        _writes.UpdateMany(_collection, new BsonDocument("author", "value"), Update, new UpdateOptions());

    protected void Record(UpdateOptions options) => _sent.Add((options.Hint.AsString, options.BypassDocumentValidation));

    static IAsyncCursor<BsonDocument> Cursor(BsonDocument[] documents)
    {
        var cursor = Substitute.For<IAsyncCursor<BsonDocument>>();
        cursor.MoveNextAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult(true), Task.FromResult(false));
        cursor.Current.Returns(documents);
        return cursor;
    }
}
