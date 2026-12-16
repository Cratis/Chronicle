// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using Cratis.Chronicle.Storage.Observation;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Observation.for_FailedPartitionStorage;

[Collection(MongoDBCollection.Name)]
public class when_paging_summaries(MongoDBFixture fixture) : when_paging_failed_partition_summaries
{
    protected override IFailedPartitionsStorage Storage { get; } = CreateStorage(fixture);

    static FailedPartitionStorage CreateStorage(MongoDBFixture fixture)
    {
        var database = new MongoClient(fixture.ConnectionString).GetDatabase(MongoDBSpecDatabaseNames.New());
        var namespaceDatabase = Substitute.For<IEventStoreNamespaceDatabase>();
        namespaceDatabase.GetCollection<FailedPartition>(WellKnownCollectionNames.FailedPartitions)
            .Returns(database.GetCollection<FailedPartition>(WellKnownCollectionNames.FailedPartitions));
        return new(namespaceDatabase);
    }
}
