// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.given;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Search;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.when_admission_is_closed;

public class and_calling_operations_on_the_closing_handle : mongodb_storage_connections
{
    IMongoDatabase _database;
    IMongoCollection<BsonDocument> _collection;
    IMongoCollection<BsonDocument> _filtered;
    IMongoIndexManager<BsonDocument> _indexes;
    IMongoSearchIndexManager _searchIndexes;
    IMongoClient _capturedClient;
    MongoAdmission _scope;
    Task _removal;

    void Establish()
    {
        _database = _connections.GetDatabase(StorageConnectionKind.Namespace, "orders+es+acme", "orders", "acme");
        _collection = _database.GetCollection<BsonDocument>("events");
        _filtered = _collection.OfType<BsonDocument>();
        _indexes = _collection.Indexes;
        _searchIndexes = _collection.SearchIndexes;
        _capturedClient = _database.Client;
    }

    void Because()
    {
        _scope = _database.Admit();
        _removal = _connections.Remove(_database);
    }

    [Fact]
    async Task should_refuse_each_database_operation() =>
        await CheckOperations(_database, ["get_DatabaseNamespace", "get_Settings"]);

    [Fact]
    async Task should_refuse_each_collection_operation() =>
        await CheckOperations(_collection, ["get_CollectionNamespace", "get_Database", "get_DocumentSerializer", "get_Settings"]);

    [Fact]
    async Task should_refuse_each_filtered_collection_operation() =>
        await CheckOperations(_filtered, ["get_CollectionNamespace", "get_Database", "get_DocumentSerializer", "get_Settings"]);

    [Fact]
    async Task should_refuse_each_index_manager_operation() =>
        await CheckOperations(_indexes, ["get_CollectionNamespace", "get_DocumentSerializer", "get_Settings"]);

    [Fact]
    async Task should_refuse_each_search_index_manager_operation() =>
        await CheckOperations(_searchIndexes, []);

    [Fact]
    async Task should_refuse_each_client_operation() =>
        await CheckOperations(_capturedClient, ["get_Settings"]);

    async Task Destroy()
    {
        _scope.Dispose();
        await _removal;
    }

    static async Task CheckOperations<THandle>(THandle handle, string[] metadata)
    {
        var unguarded = new List<string>();
        foreach (var definition in typeof(THandle).GetMethods().Where(method => !metadata.Contains(method.Name)))
        {
            var method = definition.IsGenericMethodDefinition
                ? definition.MakeGenericMethod([.. definition.GetGenericArguments().Select(_ => typeof(BsonDocument))])
                : definition;
            var error = await Catch.Exception(async () =>
            {
                var result = method.Invoke(handle, BindingFlags.DoNotWrapExceptions, null, new object?[method.GetParameters().Length], null);
                if (result is Task task)
                {
                    await task;
                }
            });
            if (error is not ObjectDisposedException)
            {
                unguarded.Add($"{method}: {error?.GetType().Name ?? "no exception"}");
            }
        }

        unguarded.ShouldBeEmpty();
    }
}
