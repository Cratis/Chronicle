// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.MongoDB;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Configuration;
using Cratis.Compliance.MongoDB;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_EventStoreNamespaceDatabase;

public class when_getting_event_data_collections_with_weak_client_settings : Specification
{
    MongoClient _client;
    EventStoreNamespaceDatabase _database;
    MongoCollectionSettings[] _scoped;
    MongoCollectionSettings _unscoped;

    void Establish()
    {
        _client = new MongoClient("mongodb://localhost:27017/?readPreference=secondary&w=1");
        var connections = Substitute.For<IMongoDBStorageConnections>();
        connections.GetDatabase(StorageConnectionKind.Namespace, Arg.Any<string>(), "orders", "default")
            .Returns(call => _client.GetDatabase(call.ArgAt<string>(1)));
        _database = new("orders", "default", Substitute.For<IMongoDBClientManager>(), Options.Create(new MongoDBOptions()), connections: connections);
    }

    void Because()
    {
        _scoped =
        [
            _database.GetEventSequenceCollectionFor(EventSequenceId.Log).Settings,
            _database.GetEventSequenceCollectionAsBsonFor(EventSequenceId.Log).Settings,
            _database.GetCollection<EncryptionKeyForIdentifier>(WellKnownCollectionNames.EncryptionKeys).Settings,
            _database.GetCollection<EncryptionKeyErasureForIdentifier>(WellKnownCollectionNames.EncryptionKeyErasures).Settings
        ];
        _unscoped = _database.GetCollection<BsonDocument>(WellKnownCollectionNames.Observers).Settings;
    }

    [Fact]
    void should_use_primary_and_majority_only_for_event_data()
    {
        foreach (var settings in _scoped)
        {
            settings.ReadPreference.ShouldEqual(ReadPreference.Primary);
            settings.ReadConcern.ShouldEqual(ReadConcern.Majority);
            settings.WriteConcern.ShouldEqual(WriteConcern.WMajority);
        }

        _unscoped.ReadPreference.ShouldEqual(ReadPreference.Secondary);
        _unscoped.ReadConcern.ShouldEqual(ReadConcern.Default);
        _unscoped.WriteConcern.ShouldEqual(WriteConcern.W1);
    }

    void Destroy()
    {
        _database.Dispose();
        _client.Dispose();
    }
}
