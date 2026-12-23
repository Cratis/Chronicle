// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Storage.MongoDB.Projections;
using MongoDB.Bson;
using MongoDB.Driver;
using KernelDefinition = Cratis.Chronicle.Concepts.ReadModels.ReadModelDefinition;

namespace Cratis.Chronicle.Storage.MongoDB.ReadModels.for_ReadModelDefinitionsStorage;

public class when_getting_all_with_secondary_reads_configured : Specification
{
    ReadModelDefinitionsStorage _storage;
    IEnumerable<KernelDefinition> _definitions;

    void Establish()
    {
        var database = Substitute.For<IEventStoreDatabase>();
        var secondary = Substitute.For<IMongoCollection<ReadModel>>();
        var primary = Substitute.For<IMongoCollection<ReadModel>>();
        database.GetCollection<ReadModel>(WellKnownCollectionNames.ReadModelDefinitions).Returns(secondary);
        secondary.WithReadPreference(ReadPreference.Primary).Returns(primary);
        SetStored(secondary, "orders");
        SetStored(primary, "orders-reverted");
        _storage = new(database);
    }

    async Task Because() => _definitions = await _storage.GetAll();

    [Fact] void should_return_the_container_name_visible_on_the_primary() => _definitions.Single().ContainerName.ShouldEqual((ReadModelContainerName)"orders-reverted");

    static void SetStored(IMongoCollection<ReadModel> collection, string containerName)
    {
        var cursor = Substitute.For<IAsyncCursor<ReadModel>>();
        cursor.MoveNextAsync(default).Returns(true, false);
        cursor.Current.Returns(
        [
            new ReadModel(
                "orders",
                containerName,
                "Orders",
                ReadModelOwner.Client,
                ReadModelSource.Code,
                ReadModelObserverType.Projection,
                "orders-projection",
                SinkDefinition.None,
                new Dictionary<string, BsonDocument>(),
                [])
        ]);
        collection.FindAsync(FilterDefinition<ReadModel>.Empty, (FindOptions<ReadModel, ReadModel>)null!).ReturnsForAnyArgs(cursor);
    }
}
