// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.given;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBStorageConnections.when_removing_a_database.given;

/// <summary>
/// A namespace database whose inserts into the 'events' collection stay pending until the spec completes them.
/// </summary>
public class a_namespace_with_a_paused_write : mongodb_storage_connections
{
    protected const string DatabaseName = "orders+es+acme";

    protected IMongoDatabase _native;
    protected IMongoCollection<BsonDocument> _events;
    protected IClientSessionHandle _session;
    protected TaskCompletionSource _write;

    protected int DropCalls => CallsTo(_client, nameof(IMongoClient.DropDatabaseAsync));

    protected int InsertCalls => CallsTo(_events, nameof(IMongoCollection<BsonDocument>.InsertOneAsync));

    void Establish()
    {
        _write = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _events = Substitute.For<IMongoCollection<BsonDocument>>();
        _events.InsertOneAsync(Arg.Any<BsonDocument>(), Arg.Any<InsertOneOptions>(), Arg.Any<CancellationToken>()).Returns(_write.Task);
        _native = Substitute.For<IMongoDatabase>();
        _native.Client.Returns(_client);
        _native.DatabaseNamespace.Returns(new DatabaseNamespace(DatabaseName));
        _native.GetCollection<BsonDocument>("events", Arg.Any<MongoCollectionSettings>()).Returns(_events);
        _client.GetDatabase(DatabaseName, Arg.Any<MongoDatabaseSettings>()).Returns(_native);
        _session = Substitute.For<IClientSessionHandle>();
        _client.StartSession().Returns(_session);
        _client.StartSessionAsync().Returns(_session);
    }

    protected static int CallsTo(object target, string method) =>
        target.ReceivedCalls().Count(_ => _.GetMethodInfo().Name == method);
}
