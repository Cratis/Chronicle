// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Generations.Bindings.for_MaterializationBindingCollections;

public class when_a_stale_caller_probes_while_another_recreates_the_catalog : Specification
{
    readonly TaskCompletionSource<List<string>> _delayedProbe = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource<string> _indexBuild = new(TaskCreationOptions.RunContinuationsAsynchronously);
    IMongoDatabase _database;
    Task _stale;
    Task _recreating;
    bool _staleCompletedBeforeIndex;

    void Establish()
    {
        _database = Substitute.For<IMongoDatabase>();
        _database.Client.Returns(Substitute.For<IMongoClient>());
        _database.DatabaseNamespace.Returns(new DatabaseNamespace("bindings"));
        var indexes = Substitute.For<IMongoIndexManager<BsonDocument>>();
        indexes.CreateOneAsync(Arg.Any<CreateIndexModel<BsonDocument>>(), Arg.Any<CreateOneIndexOptions>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult("index"), _indexBuild.Task);
        var collection = Substitute.For<IMongoCollection<BsonDocument>>();
        collection.Indexes.Returns(indexes);
        _database.GetCollection<BsonDocument>(Arg.Any<string>(), Arg.Any<MongoCollectionSettings>()).Returns(collection);
        _database.ListCollectionNamesAsync(Arg.Any<ListCollectionNamesOptions>(), Arg.Any<CancellationToken>())
            .Returns(
                _ => Cursor(_delayedProbe.Task),
                _ => Cursor(Task.FromResult(new List<string>())));
        MaterializationBindingCollections.Ensure(_database).GetAwaiter().GetResult();
    }

    static async Task<IAsyncCursor<string>> Cursor(Task<List<string>> names)
    {
        var batch = await names;
        var cursor = Substitute.For<IAsyncCursor<string>>();
        cursor.MoveNextAsync(Arg.Any<CancellationToken>()).Returns(true, false);
        cursor.Current.Returns(batch);
        return cursor;
    }

    async Task Because()
    {
        _stale = MaterializationBindingCollections.Ensure(_database);
        _recreating = MaterializationBindingCollections.Ensure(_database);
        await Task.Delay(100);
        _delayedProbe.SetResult([
            WellKnownCollectionNames.MaterializationBindings,
            WellKnownCollectionNames.MaterializationPublicationReceipts,
            WellKnownCollectionNames.FenceGates]);
        await Task.Delay(100);
        _staleCompletedBeforeIndex = _stale.IsCompleted;
        _indexBuild.SetResult("index");
        await _stale;
        await _recreating;
    }

    [Fact] void should_wait_for_the_replacement_initialization() => _staleCompletedBeforeIndex.ShouldBeFalse();
}
