// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.given;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections;

/// <summary>
/// The client of a database handle is admitted against that database, so it must not reach another database whose
/// removal would not wait for it.
/// </summary>
public class when_using_a_handles_client_for_another_database : mongodb_storage_connections
{
    IMongoClient _handleClient;
    Exception? _openingAnother;
    Exception? _bulkWritingAnother;
    Exception? _droppingAnother;
    IMongoDatabase _sameDatabase;

    void Establish() => _handleClient = _connections.GetDatabase(StorageConnectionKind.Namespace, "orders+es+acme", "orders", "acme").Client;

    async Task Because()
    {
        _openingAnother = Catch.Exception(() => _handleClient.GetDatabase("orders+es+other"));
        _bulkWritingAnother = await Catch.Exception(() => _handleClient.BulkWriteAsync(
        [
            new BulkWriteInsertOneModel<BsonDocument>(new CollectionNamespace("orders+es+acme", "events"), new BsonDocument()),
            new BulkWriteInsertOneModel<BsonDocument>(new CollectionNamespace("orders+es+other", "events"), new BsonDocument())
        ]));
        _droppingAnother = await Catch.Exception(() => _handleClient.DropDatabaseAsync("orders+es+other"));
        _sameDatabase = _handleClient.GetDatabase("orders+es+acme");
    }

    [Fact] void should_refuse_opening_another_database() => _openingAnother.ShouldBeOfExactType<CrossDatabaseAccessRefused>();
    [Fact] void should_refuse_a_bulk_write_reaching_another_database() => _bulkWritingAnother.ShouldBeOfExactType<CrossDatabaseAccessRefused>();
    [Fact] void should_refuse_dropping_another_database() => _droppingAnother.ShouldBeOfExactType<CrossDatabaseAccessRefused>();
    [Fact] void should_not_forward_the_bulk_write() => _client.DidNotReceive().BulkWriteAsync(Arg.Any<IReadOnlyList<BulkWriteModel>>(), Arg.Any<ClientBulkWriteOptions>(), Arg.Any<CancellationToken>());
    [Fact] void should_not_forward_the_drop() => _client.DidNotReceive().DropDatabaseAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    [Fact] void should_open_its_own_database() => _sameDatabase.DatabaseNamespace.DatabaseName.ShouldEqual("orders+es+acme");
}
