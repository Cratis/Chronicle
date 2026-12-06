// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_EventStoreDatabase;

public class when_a_namespace_open_fails : given.all_dependencies
{
    readonly InvalidOperationException _failure = new();
    IMongoDBStorageConnections _connections;
    EventStoreDatabase _database;
    Exception? _error;

    void Establish()
    {
        var database = Substitute.For<IMongoDatabase>();
        _connections = Substitute.For<IMongoDBStorageConnections>();
        _connections.GetDatabase(StorageConnectionKind.Namespace, Arg.Any<string>(), "Ada", "Contoso")
            .Returns(_ => throw _failure, _ => database);
        _database = new EventStoreDatabase("Ada", _clientManager, _options, _storageOptions, _connections);
    }

    void Because()
    {
        _error = Catch.Exception(() => _database.GetNamespaceDatabase("Contoso"));
        _database.GetNamespaceDatabase("Contoso");
    }

    [Fact] void should_make_the_original_failure_visible() => ReferenceEquals(_error, _failure).ShouldBeTrue();
    [Fact] void should_open_again_on_the_next_call() => _connections.Received(2).GetDatabase(StorageConnectionKind.Namespace, Arg.Any<string>(), "Ada", "Contoso");
}
