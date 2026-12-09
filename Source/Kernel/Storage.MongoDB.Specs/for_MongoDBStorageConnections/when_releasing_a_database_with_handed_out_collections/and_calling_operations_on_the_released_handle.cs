// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.given;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.when_releasing_a_database_with_handed_out_collections;

public class and_calling_operations_on_the_released_handle : mongodb_storage_connections
{
    IMongoDatabase _database;
    IMongoCollection<BsonDocument> _collection;

    void Establish()
    {
        _database = _connections.GetDatabase(StorageConnectionKind.Namespace, "orders+es+acme", "orders", "acme");
        _collection = _database.GetCollection<BsonDocument>("events");
        _connections.Release(_database);
    }

    [Fact]
    async Task should_refuse_each_database_operation() =>
        await CheckOperations(_database, ["get_Client", "get_DatabaseNamespace", "get_Settings"]);

    [Fact]
    async Task should_refuse_each_collection_operation() =>
        await CheckOperations(_collection, ["get_CollectionNamespace", "get_Database", "get_DocumentSerializer", "get_Settings"]);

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
                // The guard must reject the operation before the driver can inspect any arguments.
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
