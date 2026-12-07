// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.MongoDB;
using Cratis.Choreography.Storage.MongoDB.Serialization;
using Cratis.Chronicle.Configuration;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_Database;

public class when_a_read_model_open_fails : Specification
{
    readonly InvalidOperationException _failure = new();
    Database _database;
    IMongoDatabase _resolved;
    IMongoDatabase _opened;
    Exception? _error;

    void Establish()
    {
        _resolved = Substitute.For<IMongoDatabase>();
        var connections = Substitute.For<IMongoDBStorageConnections>();
        connections.GetDatabase(StorageConnectionKind.ReadModels, Arg.Any<string>(), "Ada", "Contoso")
            .Returns(_ => throw _failure, _ => _resolved);
        _database = new Database(
            Substitute.For<IMongoDBClientManager>(),
            Options.Create(new MongoDBOptions()),
            Substitute.For<ICustomSerializers>(),
            connections: connections);
    }

    void Because()
    {
        _error = Catch.Exception(() => _database.GetReadModelDatabase("Ada", "Contoso"));
        _opened = _database.GetReadModelDatabase("Ada", "Contoso");
    }

    [Fact] void should_make_the_original_failure_visible() => ReferenceEquals(_error, _failure).ShouldBeTrue();
    [Fact] void should_open_the_read_model_database_on_the_next_call() => ReferenceEquals(_opened, _resolved).ShouldBeTrue();
}
