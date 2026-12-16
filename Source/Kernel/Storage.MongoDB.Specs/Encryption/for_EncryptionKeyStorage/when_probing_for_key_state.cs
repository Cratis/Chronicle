// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Compliance;
using Cratis.Chronicle.Storage.MongoDB;
using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Compliance.MongoDB.for_EncryptionKeyStorage;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class when_probing_for_key_state(ReplicaSetMongoDBFixture fixture) : Specification
{
    readonly string _databaseName = $"key-probe-{Guid.NewGuid():N}";
    MongoClient _client;
    IEncryptionKeyStorage _storage;
    bool _foundGuard;
    bool _foundAbsent;

    async Task Establish()
    {
        _client = new MongoClient(fixture.ConnectionString);
        var mongo = _client.GetDatabase(_databaseName);
        var database = Substitute.For<IDatabase>();
        var eventStore = Substitute.For<IEventStoreDatabase>();
        var namespaceDatabase = Substitute.For<IEventStoreNamespaceDatabase>();
        database.GetEventStoreDatabase(EventStoreName.NotSet).Returns(eventStore);
        eventStore.GetNamespaceDatabase(EventStoreNamespaceName.NotSet).Returns(namespaceDatabase);
        namespaceDatabase.GetCollection<EncryptionKeyForIdentifier>("encryption-keys").Returns(mongo.GetCollection<EncryptionKeyForIdentifier>("encryption-keys"));
        namespaceDatabase.GetCollection<EncryptionKeyErasureForIdentifier>("encryption-key-erasures").Returns(mongo.GetCollection<EncryptionKeyErasureForIdentifier>("encryption-key-erasures"));
        namespaceDatabase.GetCollection<BsonDocument>("EncryptionKeyExternalFences").Returns(mongo.GetCollection<BsonDocument>("EncryptionKeyExternalFences"));

        var storage = new EncryptionKeyStorage(database);
        await storage.ReadFor(EventStoreName.NotSet, EventStoreNamespaceName.NotSet, "guarded");
        _storage = storage;
    }

    async Task Because()
    {
        _foundGuard = await _storage.HasKeyStateFor(EventStoreName.NotSet, EventStoreNamespaceName.NotSet, "guarded");
        _foundAbsent = await _storage.HasKeyStateFor(EventStoreName.NotSet, EventStoreNamespaceName.NotSet, "not-stored");
    }

    Task Destroy() => _client.DropDatabaseAsync(_databaseName);

    [Fact] void should_distinguish_an_empty_guard_from_absence() => (_foundGuard, _foundAbsent).ShouldEqual((true, false));
}
