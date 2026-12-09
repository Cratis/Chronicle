// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using Cratis.Arc.Connections;
using Cratis.Chronicle.Configuration;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_EventStoreNamespaceDatabase;

public class when_disposing_with_a_previously_obtained_client : given.all_dependencies
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [SuppressMessage("Performance", "CA1849:Call async methods when in an async method", Justification = "The spec exercises both session entry points.")]
    async Task should_allow_sessions_only_before_release(bool useStorageConnections)
    {
        _options.Value.Server = "mongodb://localhost:27017";
        var startingSession = Substitute.For<IClientSessionHandle>();
        var startingSessionAsync = Substitute.For<IClientSessionHandle>();
        _client.StartSession().Returns(startingSession);
        _client.StartSessionAsync().Returns(startingSessionAsync);
        _clientManager.Acquire(Arg.Any<MongoClientSettings>()).Returns(_client);
        _client.GetDatabase(Arg.Any<string>(), Arg.Any<MongoDatabaseSettings>()).Returns(_ =>
        {
            var database = Substitute.For<IMongoDatabase>();
            database.Client.Returns(_client);
            return database;
        });
        var connections = useStorageConnections
            ? new MongoDBStorageConnections(
                _options,
                new StorageConnectionResolution(
                    WellKnownConnectionStorage.MongoDB, new ConnectionResolutionOptions(), Substitute.For<IConnectionResolverFactory>()),
                _clientManager)
            : null;
        using var databaseHandle = new EventStoreNamespaceDatabase("orders", "acme", _clientManager, _options, _storageOptions, connections);
        var client = databaseHandle.Client;

        using var session = client.StartSession();
        using var sessionAsync = await client.StartSessionAsync();
        databaseHandle.Dispose();

        Catch.Exception(() => session.StartTransaction()).ShouldBeOfExactType<ObjectDisposedException>();
        Catch.Exception(() => sessionAsync.StartTransaction()).ShouldBeOfExactType<ObjectDisposedException>();
        Catch.Exception(() => client.StartSession()).ShouldBeOfExactType<ObjectDisposedException>();
        (await Catch.Exception(() => client.StartSessionAsync())).ShouldBeOfExactType<ObjectDisposedException>();
        Catch.Exception(() => client.GetDatabase("orders+es+acme")).ShouldBeOfExactType<ObjectDisposedException>();
    }
}
