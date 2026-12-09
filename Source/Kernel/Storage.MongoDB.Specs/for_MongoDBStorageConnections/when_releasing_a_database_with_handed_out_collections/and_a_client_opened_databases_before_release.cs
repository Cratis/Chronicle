// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.given;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.when_releasing_a_database_with_handed_out_collections;

public class and_a_client_opened_databases_before_release : mongodb_storage_connections
{
    IMongoDatabase _origin;
    IMongoDatabase[] _opened;
    Exception?[] _errors;

    void Establish()
    {
        _origin = _connections.GetDatabase(StorageConnectionKind.Namespace, "orders+es+acme", "orders", "acme");
        var client = _origin.Client;
        _opened = [client.GetDatabase("orders+es+acme"), client.GetDatabase("Orders+es+Acme")];
    }

    async Task Because()
    {
        _connections.Release(_origin);
        _errors = await Task.WhenAll(_opened.Select(database => Catch.Exception(() => database.ListCollectionsAsync())));
    }

    [Fact] void should_revoke_both_database_handles() => Assert.All(_errors, error => error.ShouldBeOfExactType<ObjectDisposedException>());
}
