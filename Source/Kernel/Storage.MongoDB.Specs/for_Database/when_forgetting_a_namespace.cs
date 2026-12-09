// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.MongoDB;
using Cratis.Choreography.Storage.MongoDB.Serialization;
using Cratis.Chronicle.Configuration;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_Database;

public class when_forgetting_a_namespace : Specification
{
    IMongoDBStorageConnections _connections;
    Database _database;
    IMongoDatabase _namespaceDatabase;
    IMongoDatabase _readModels;
    IEventStoreNamespaceDatabase _oldNamespace;
    IEventStoreNamespaceDatabase _newNamespace;
    IMongoDatabase _newReadModels;
    Exception? _straggler;

    void Establish()
    {
        _connections = Substitute.For<IMongoDBStorageConnections>();
        _namespaceDatabase = Substitute.For<IMongoDatabase>();
        _readModels = Substitute.For<IMongoDatabase>();
        _connections.GetDatabase(StorageConnectionKind.Namespace, Arg.Any<string>(), "store", "namespace")
            .Returns(_namespaceDatabase, Substitute.For<IMongoDatabase>());
        _connections.GetDatabase(StorageConnectionKind.ReadModels, Arg.Any<string>(), "store", "namespace")
            .Returns(_readModels, Substitute.For<IMongoDatabase>());
        _database = new(Substitute.For<IMongoDBClientManager>(), Options.Create(new MongoDBOptions()), Substitute.For<ICustomSerializers>(), connections: _connections);
        _oldNamespace = _database.GetEventStoreDatabase("store").GetNamespaceDatabase("namespace");
        _database.GetReadModelDatabase("store", "namespace");
    }

    void Because()
    {
        var store = _database.GetEventStoreDatabase("store");
        store.ForgetNamespace("namespace");
        _straggler = Catch.Exception(() => _oldNamespace.GetCollection<object>("test"));
        _newNamespace = store.GetNamespaceDatabase("namespace");
        _newReadModels = _database.GetReadModelDatabase("store", "namespace");
    }

    [Fact] void should_release_the_namespace_database() => _connections.Received(1).Release(_namespaceDatabase);
    [Fact] void should_release_the_read_model_database() => _connections.Received(1).Release(_readModels);
    [Fact] void should_reopen_the_namespace_database() => ReferenceEquals(_oldNamespace, _newNamespace).ShouldBeFalse();
    [Fact] void should_reopen_the_read_model_database() => ReferenceEquals(_readModels, _newReadModels).ShouldBeFalse();
    [Fact] void should_reject_use_of_the_old_namespace_handle() => (_straggler is ObjectDisposedException).ShouldBeTrue();
}
