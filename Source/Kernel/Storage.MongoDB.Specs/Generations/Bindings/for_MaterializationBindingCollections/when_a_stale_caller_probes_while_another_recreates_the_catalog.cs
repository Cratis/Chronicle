// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Generations.Bindings.for_MaterializationBindingCollections;

public class when_a_stale_caller_probes_while_another_recreates_the_catalog : Specification
{
    readonly TaskCompletionSource _indexStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource<string> _indexBuild = new(TaskCreationOptions.RunContinuationsAsynchronously);
    IMongoDatabase _database;
    Task _recreating;
    bool _staleCompletedBeforeIndex;

    void Establish()
    {
        _database = Substitute.For<IMongoDatabase>();
        _database.Client.Returns(Substitute.For<IMongoClient>());
        _database.DatabaseNamespace.Returns(new DatabaseNamespace("bindings"));
        var indexes = Substitute.For<IMongoIndexManager<BsonDocument>>();
        indexes.CreateOneAsync(Arg.Any<CreateIndexModel<BsonDocument>>(), Arg.Any<CreateOneIndexOptions>(), Arg.Any<CancellationToken>())
            .Returns(
                _ => Task.FromResult("index"),
                _ =>
                {
                    _indexStarted.SetResult();
                    return _indexBuild.Task;
                });
        var collection = Substitute.For<IMongoCollection<BsonDocument>>();
        collection.Indexes.Returns(indexes);
        _database.GetCollection<BsonDocument>(Arg.Any<string>(), Arg.Any<MongoCollectionSettings>()).Returns(collection);
        _database.ListCollectionNamesAsync(Arg.Any<ListCollectionNamesOptions>(), Arg.Any<CancellationToken>())
            .Returns(
                _ =>
                {
                    // Let the other caller replace the catalog while the first caller is still inside its probe.
                    _recreating = MaterializationBindingCollections.Ensure(_database);
                    return Cursor([
                        WellKnownCollectionNames.MaterializationBindings,
                        WellKnownCollectionNames.MaterializationPublicationReceipts,
                        WellKnownCollectionNames.FenceGates]);
                },
                _ => Cursor([]));
        MaterializationBindingCollections.Ensure(_database).GetAwaiter().GetResult();
    }

    static Task<IAsyncCursor<string>> Cursor(List<string> names)
    {
        var cursor = Substitute.For<IAsyncCursor<string>>();
        cursor.MoveNextAsync(Arg.Any<CancellationToken>()).Returns(true, false);
        cursor.Current.Returns(names);
        return Task.FromResult(cursor);
    }

    async Task Because()
    {
        var stale = MaterializationBindingCollections.Ensure(_database);
        await _indexStarted.Task.WaitAsync(TimeSpan.FromSeconds(10));
        _staleCompletedBeforeIndex = stale.IsCompleted;
        _indexBuild.SetResult("index");
        await Task.WhenAll(stale, _recreating).WaitAsync(TimeSpan.FromSeconds(10));
    }

    [Fact] void should_wait_for_the_replacement_initialization() => _staleCompletedBeforeIndex.ShouldBeFalse();
}
