// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.MongoDB.Projections;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using MongoDB.Driver;
using KernelDefinition = Cratis.Chronicle.Concepts.ReadModels.ReadModelDefinition;

namespace Cratis.Chronicle.Storage.MongoDB.ReadModels.for_ReadModelDefinitionsStorage.given;

public class a_read_model_definitions_storage(MongoDBFixture fixture) : Specification
{
    readonly string _databaseName = MongoDBSpecDatabaseNames.New();
    MongoClient _client;
    protected IMongoDatabase _database;
    protected ReadModelDefinitionsStorage _storage;

    void Establish()
    {
        _client = new MongoClient(fixture.ConnectionString);
        _database = _client.GetDatabase(_databaseName);
        _storage = CreateStorage(WellKnownCollectionNames.ReadModelDefinitions);
    }

    protected ReadModelDefinitionsStorage CreateStorage(string collectionName)
    {
        var eventStoreDatabase = Substitute.For<IEventStoreDatabase>();
        eventStoreDatabase.GetCollection<ReadModel>(WellKnownCollectionNames.ReadModelDefinitions)
            .Returns(_database.GetCollection<ReadModel>(collectionName));
        return new(eventStoreDatabase);
    }

    protected static KernelDefinition Definition(string identifier) => new(
        identifier,
        "orders-container",
        "Orders",
        ReadModelOwner.Client,
        ReadModelSource.Code,
        ReadModelObserverType.Projection,
        "orders-projection",
        SinkDefinition.None,
        new Dictionary<ReadModelGeneration, JsonSchema>
        {
            [ReadModelGeneration.First] = JsonSchema.FromJson("""{"type":"object","properties":{"id":{"type":"string"}}}"""),
            [2] = JsonSchema.FromJson("""{"type":"object","properties":{"id":{"type":"string"},"name":{"type":"string"}}}""")
        },
        []);

    Task Destroy() => _client.DropDatabaseAsync(_databaseName);
}
