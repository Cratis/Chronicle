// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Generations.Bindings.for_MongoDBMaterializationBindingStorage;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class when_adopting_after_the_database_is_recreated(ReplicaSetMongoDBFixture fixture) : given.a_mongo_binding(fixture)
{
    async Task Establish()
    {
        await Database.Client.DropDatabaseAsync(Database.DatabaseNamespace.DatabaseName);
        await Database.CreateCollectionAsync("models");
    }

    Task Because() => _storage.TryAdoptFirst(_store, _key, _first);

    [Fact]
    async Task should_restore_the_binding_catalog()
    {
        using var collections = await Database.ListCollectionNamesAsync();
        var names = await collections.ToListAsync();
        names.ShouldContain(WellKnownCollectionNames.MaterializationBindings);
        names.ShouldContain(WellKnownCollectionNames.MaterializationPublicationReceipts);
        names.ShouldContain(WellKnownCollectionNames.FenceGates);

        using var indexes = await Database.GetCollection<BsonDocument>(WellKnownCollectionNames.MaterializationBindings).Indexes.ListAsync();
        (await indexes.ToListAsync()).Select(_ => _["key"]).ShouldContain(new BsonDocument("generations.destination", 1));
    }
}
