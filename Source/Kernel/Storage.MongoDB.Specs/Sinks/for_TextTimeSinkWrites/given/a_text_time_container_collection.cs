// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_TextTimeSinkWrites.given;

public class a_text_time_container_collection : Specification
{
    private protected TextTimeSinkWrites _writes;
    protected IMongoCollection<BsonDocument> _collection;
    protected List<BsonDocument> _indexes;
    protected List<(string Hint, bool? Bypass)> _sent = [];

    /// <summary>
    /// The failures the next updates of many documents run into, in order.
    /// </summary>
    protected Queue<Exception> _failures = new();

    protected static UpdateDefinition<BsonDocument> Update => new BsonDocument("$set", new BsonDocument("name", "joined"));

    protected static BsonDocument Index(string name, params string[] fields) =>
        new() { { "name", name }, { "key", new BsonDocument(fields.Select(field => new BsonElement(field, 1))) } };

    void Establish()
    {
        _writes = new();
        _indexes = [Index(TextTimeContainer.IndexName, "_id", "__cratis_times_of_day")];
        _collection = Substitute.For<IMongoCollection<BsonDocument>>();
        _collection.CollectionNamespace.Returns(new CollectionNamespace("database", "things"));
        _collection.Indexes.ListAsync(Arg.Any<CancellationToken>()).Returns(_ => Task.FromResult(Cursor(_indexes.ToArray())));
        _collection.Database.ListCollectionsAsync(Arg.Any<ListCollectionsOptions>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(Cursor([new BsonDocument("options", new BsonDocument())])));
        _collection.UpdateManyAsync(Arg.Any<FilterDefinition<BsonDocument>>(), Arg.Any<UpdateDefinition<BsonDocument>>(), Arg.Any<UpdateOptions>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                Record(call.Arg<UpdateOptions>());
                return _failures.TryDequeue(out var failure)
                    ? Task.FromException<UpdateResult>(failure)
                    : Task.FromResult<UpdateResult>(new UpdateResult.Acknowledged(1, 1, null));
            });
    }

    protected Task<UpdateResult> Join(string property) =>
        _writes.UpdateMany(_collection, new BsonDocument(property, "value"), Update, new UpdateOptions());

    protected void Record(UpdateOptions options) => _sent.Add((options.Hint.AsString, options.BypassDocumentValidation));

    static IAsyncCursor<BsonDocument> Cursor(BsonDocument[] documents)
    {
        var cursor = Substitute.For<IAsyncCursor<BsonDocument>>();
        cursor.MoveNextAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult(true), Task.FromResult(false));
        cursor.Current.Returns(documents);
        return cursor;
    }
}
