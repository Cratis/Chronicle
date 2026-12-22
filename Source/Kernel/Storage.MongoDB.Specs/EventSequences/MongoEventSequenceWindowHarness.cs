// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Compliance;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.EventTypes;
using Cratis.Chronicle.Storage.Identities;
using Cratis.Compliance.MongoDB;
using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.EventSequences;

/// <summary>
/// Runs the shared window contract against MongoDB with real append and cursor conversion.
/// </summary>
public class MongoEventSequenceWindowHarness : IEventSequenceWindowHarness
{
    IMongoClient? _client;
    string? _databaseName;
    IMongoDatabase? _database;

    /// <summary>
    /// Gets the replica-set fixture providing the database.
    /// </summary>
    public ReplicaSetMongoDBFixture Fixture { get; init; } = null!;

    /// <inheritdoc/>
    public Task<IEventSequenceStorage> CreateStorage() => CreateStorage("window-store", "window-namespace", null);

    internal Task<IEventSequenceStorage> CreateStorage(EventStoreName store, EventStoreNamespaceName tenant, IEventTypesStorage? eventTypes)
    {
        _databaseName = MongoDBSpecDatabaseNames.New();
        _client = new MongoClient(Fixture.ConnectionString);
        var database = _database = _client.GetDatabase(_databaseName);
        var namespaceDatabase = Substitute.For<IEventStoreNamespaceDatabase>();
        namespaceDatabase.Client.Returns(_client);
        namespaceDatabase.GetEventSequenceCollectionFor(Arg.Any<EventSequenceId>()).Returns(database.GetCollection<Event>("event-log"));
        namespaceDatabase.GetEventSequenceCollectionAsBsonFor(Arg.Any<EventSequenceId>()).Returns(database.GetCollection<BsonDocument>("event-log"));
        if (eventTypes is null)
        {
            eventTypes = Substitute.For<IEventTypesStorage>();
            eventTypes.GetFor(Arg.Any<EventTypeId>(), Arg.Any<EventTypeGeneration?>()).Returns(call =>
                new EventTypeSchema(new EventType(call.Arg<EventTypeId>(), EventTypeGeneration.First), EventTypeOwner.None, EventTypeSource.Unknown, new JsonSchema()));
        }
        var identities = Substitute.For<IIdentityStorage>();
        identities.GetFor(Arg.Any<IEnumerable<IdentityId>>()).Returns(Identity.System);
        var converter = new Json.ExpandoObjectConverter(new TypeFormats());
        return Task.FromResult<IEventSequenceStorage>(new EventSequenceStorage(
            store,
            tenant,
            EventSequenceId.Log,
            namespaceDatabase,
            new EventConverter(store, tenant, eventTypes, identities, converter),
            eventTypes,
            identities,
            converter,
            new JsonSerializerOptions(),
            Substitute.For<ILogger<EventSequenceStorage>>()));
    }

    internal IEncryptionKeyStorage CreateKeyStorage()
    {
        var database = _database!;
        var root = Substitute.For<IDatabase>();
        var store = Substitute.For<IEventStoreDatabase>();
        var tenant = Substitute.For<IEventStoreNamespaceDatabase>();
        root.GetEventStoreDatabase(Arg.Any<EventStoreName>()).Returns(store);
        store.GetNamespaceDatabase(Arg.Any<EventStoreNamespaceName>()).Returns(tenant);
        tenant.GetCollection<EncryptionKeyForIdentifier>(Arg.Any<string?>()).Returns(call => database.GetCollection<EncryptionKeyForIdentifier>(call.Arg<string?>()));
        tenant.GetCollection<EncryptionKeyErasureForIdentifier>(Arg.Any<string?>()).Returns(call => database.GetCollection<EncryptionKeyErasureForIdentifier>(call.Arg<string?>()));
        tenant.GetCollection<BsonDocument>(Arg.Any<string?>()).Returns(call => database.GetCollection<BsonDocument>(call.Arg<string?>()));
        return new Cratis.Compliance.MongoDB.EncryptionKeyStorage(root);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_client is not null && _databaseName is not null)
        {
            _client.DropDatabase(_databaseName);
            _client.Dispose();
        }

        GC.SuppressFinalize(this);
    }
}
