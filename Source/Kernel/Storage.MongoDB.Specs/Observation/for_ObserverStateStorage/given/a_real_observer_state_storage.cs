// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Observation.for_ObserverStateStorage.given;

public class a_real_observer_state_storage(ReplicaSetMongoDBFixture fixture) : Specification
{
    IMongoClient _client;
    string _databaseName;

    protected ObserverStateStorage _storage;
    protected IMongoCollection<ObserverState> _collection;
    protected FailedPartitionStorage _failedPartitionStorage;

    void Establish()
    {
        _client = new MongoClient(fixture.ConnectionString);
        _databaseName = MongoDBSpecDatabaseNames.New();
        var database = _client.GetDatabase(_databaseName);
        var namespaceDatabase = Substitute.For<IEventStoreNamespaceDatabase>();
        _collection = database.GetCollection<ObserverState>(WellKnownCollectionNames.Observers);
        namespaceDatabase.GetObserverStateCollection().Returns(_collection);
        namespaceDatabase.GetCollection<FailedPartition>(WellKnownCollectionNames.FailedPartitions)
            .Returns(database.GetCollection<FailedPartition>(WellKnownCollectionNames.FailedPartitions));
        _storage = new(namespaceDatabase);
        _failedPartitionStorage = new(namespaceDatabase);
    }

    Task Destroy() => _client.DropDatabaseAsync(_databaseName);
}
