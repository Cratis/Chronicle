// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_ensuring_indexes;

/// <summary>
/// Creating an index would create an empty live collection beside a rebuilt one that is still to be published. When the
/// server cannot find out whether there is one, it creates nothing (#7293).
/// </summary>
public class and_an_unfinished_publish_cannot_be_looked_for : given.a_sink_with_indexes
{
    readonly TimeoutException _failure = new("the server did not answer");
    Exception _error;

    void Establish()
    {
        var database = Substitute.For<IMongoDatabase>();
        database.GetCollection<BsonDocument>(Arg.Any<string>(), Arg.Any<MongoCollectionSettings>()).Returns(_collection);
        database.ListCollectionNamesAsync(Arg.Any<ListCollectionNamesOptions>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<IAsyncCursor<string>>(_failure));
        _indexCursor.MoveNextAsync(Arg.Any<CancellationToken>()).Returns(false);
        _sink = new Sink(
            _readModel,
            _converter,
            new SinkCollections(_readModel, database),
            _changesetConverter,
            _expandoObjectConverter,
            Substitute.For<IReadModelChangeStreams>());
    }

    async Task Because() => _error = await Catch.Exception(_sink.EnsureIndexes);

    [Fact] void should_propagate_the_failure() => _error.ShouldBeSame(_failure);

    [Fact] void should_not_create_any_index() =>
        _indexManager.DidNotReceive().CreateOneAsync(
            Arg.Any<CreateIndexModel<BsonDocument>>(),
            Arg.Any<CreateOneIndexOptions>(),
            Arg.Any<CancellationToken>());
}
