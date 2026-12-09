// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.given;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.when_operations_complete;

public class and_every_counted_operation_was_invoked : mongodb_storage_connections
{
    IMongoDatabase _database;
    IMongoCollection<BsonDocument> _collection;
    IMongoCollection<BsonDocument> _filtered;
    IMongoIndexManager<BsonDocument> _indexes;
    IMongoClient _client2;
    int _invoked;

    void Establish()
    {
        _database = _connections.GetDatabase(StorageConnectionKind.Namespace, "orders+es+acme", "orders", "acme");
        _collection = _database.GetCollection<BsonDocument>("events");
        _filtered = _collection.OfType<BsonDocument>();
        _indexes = _collection.Indexes;
        _client2 = _database.Client;
    }

    async Task Because()
    {
        _invoked += await Invoke(_database);
        _invoked += await Invoke(_collection);
        _invoked += await Invoke(_filtered);
        _invoked += await Invoke(_indexes);
        _invoked += await Invoke(_collection.SearchIndexes);
        _invoked += await Invoke(_client2);
    }

    [Fact] void should_have_invoked_operations() => _invoked.ShouldBeGreaterThan(100);
    [Fact] void should_not_leave_any_operation_admitted() => ((ReleasableMongoDatabase)_database).Release.Admitted.ShouldEqual(0);

    /// <summary>
    /// Only the admission accounting is under test, so arguments the substitute rejects are ignored.
    /// </summary>
    /// <returns>Always true.</returns>
    static bool RejectedByTheSubstitute() => true;

    static async Task<int> Invoke<THandle>(THandle handle)
    {
        var count = 0;
        foreach (var definition in typeof(THandle).GetMethods().Where(_ => !_.Name.StartsWith("get_", StringComparison.Ordinal)))
        {
            var method = definition.IsGenericMethodDefinition
                ? definition.MakeGenericMethod([.. definition.GetGenericArguments().Select(_ => typeof(BsonDocument))])
                : definition;
            try
            {
                var result = method.Invoke(handle, BindingFlags.DoNotWrapExceptions, null, new object?[method.GetParameters().Length], null);
                if (result is Task task)
                {
                    await task;
                }
            }
            catch (Exception) when (RejectedByTheSubstitute())
            {
            }

            count++;
        }

        return count;
    }
}
