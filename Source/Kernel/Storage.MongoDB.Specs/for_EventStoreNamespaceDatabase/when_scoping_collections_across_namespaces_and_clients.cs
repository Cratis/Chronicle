// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.MongoDB;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_EventStoreNamespaceDatabase;

public class when_scoping_collections_across_namespaces_and_clients : Specification
{
    const string ConnectionString = "mongodb://localhost:27017/?readPreference=secondary&w=1";

    ILogger<EventStoreNamespaceDatabase> _logger;
    int _warningsForFirstClient;
    int _warningsForBothClients;

    void Establish()
    {
        _logger = Substitute.For<ILogger<EventStoreNamespaceDatabase>>();
        _logger.IsEnabled(LogLevel.Warning).Returns(true);
    }

    void Because()
    {
        using var first = new MongoClient(ConnectionString);
        using var second = new MongoClient(ConnectionString);
        ScopeCollections(first, "one");
        ScopeCollections(first, "two");
        _warningsForFirstClient = CountWarnings();
        ScopeCollections(second, "one");
        _warningsForBothClients = CountWarnings();
    }

    [Fact]
    void should_warn_once_per_client_not_per_namespace_or_collection()
    {
        _warningsForFirstClient.ShouldEqual(1);
        _warningsForBothClients.ShouldEqual(2);
    }

    void ScopeCollections(MongoClient client, string namespaceName)
    {
        var connections = Substitute.For<IMongoDBStorageConnections>();
        connections.GetDatabase(StorageConnectionKind.Namespace, Arg.Any<string>(), "orders", namespaceName)
            .Returns(call => client.GetDatabase(call.ArgAt<string>(1)));
        using var database = new EventStoreNamespaceDatabase(
            "orders", namespaceName, Substitute.For<IMongoDBClientManager>(), Options.Create(new MongoDBOptions()), connections: connections)
        {
            IndexLogger = _logger
        };
        database.GetEventSequenceCollectionFor(EventSequenceId.Log);
        database.GetEventSequenceCollectionAsBsonFor(new EventSequenceId("other-sequence"));
    }

    int CountWarnings() => _logger.ReceivedCalls().Count(call =>
        call.GetMethodInfo().Name == nameof(ILogger.Log) && call.GetArguments()[0] is LogLevel.Warning);
}
