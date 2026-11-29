// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using MongoDB.Driver;

using KernelObserverState = Cratis.Chronicle.Storage.Observation.ObserverState;

namespace Cratis.Chronicle.Storage.MongoDB.Observation.for_ObserverStateStorage;

/// <summary>
/// Proves that an observer whose failed partitions total more than MongoDB's 16 MB document limit can still be
/// read through <see cref="ObserverStateStorage.Get"/> and <see cref="ObserverStateStorage.GetAll"/>, with both
/// reporting the correct failed partition count without embedding the partitions themselves
/// (Cratis/Chronicle#6257). Runs against a real MongoDB.
/// </summary>
/// <param name="fixture">The shared <see cref="MongoDBFixture"/> providing a MongoDB container.</param>
[Collection(MongoDBCollection.Name)]
public class when_an_observer_has_failed_partitions_exceeding_16_mb(MongoDBFixture fixture) : Specification
{
    const int PartitionCount = 20;
    const int StackTraceLength = 1_000_000;

    static readonly ObserverId _observerId = "c9a35a0c-3e9e-4d9a-9a3a-2f6a2f6a2f6a";

    IMongoClient _client = default!;
    string _databaseName = default!;
    ObserverStateStorage _observerStateStorage = default!;
    FailedPartitionStorage _failedPartitionStorage = default!;

    KernelObserverState _got = default!;
    IEnumerable<KernelObserverState> _all = default!;

    async Task Establish()
    {
        _databaseName = MongoDBSpecDatabaseNames.New();
        _client = new MongoClient(fixture.ConnectionString);
        var database = _client.GetDatabase(_databaseName);

        var namespaceDatabase = Substitute.For<IEventStoreNamespaceDatabase>();
        namespaceDatabase.GetObserverStateCollection().Returns(database.GetCollection<ObserverState>(WellKnownCollectionNames.Observers));
        namespaceDatabase.GetCollection<FailedPartition>(WellKnownCollectionNames.FailedPartitions)
            .Returns(database.GetCollection<FailedPartition>(WellKnownCollectionNames.FailedPartitions));

        _observerStateStorage = new(namespaceDatabase);
        _failedPartitionStorage = new(namespaceDatabase);

        await database.GetCollection<ObserverState>(WellKnownCollectionNames.Observers).InsertOneAsync(new ObserverState
        {
            Id = _observerId,
            RunningState = ObserverRunningState.Active
        });

        // Each attempt's stack trace is ~1 MB, so the partitions for this one observer total well over the 16 MB
        // a single joined document can hold - exactly the shape that broke the old embedding $lookup.
        var stackTrace = new string('x', StackTraceLength);
        var failedPartitions = new FailedPartitions();
        for (var index = 0; index < PartitionCount; index++)
        {
            failedPartitions.RegisterAttempt((Key)$"partition-{index}", (ulong)index, [$"failure {index}"], stackTrace);
        }
        foreach (var partition in failedPartitions.Partitions)
        {
            partition.ObserverId = _observerId;
        }
        await _failedPartitionStorage.Save(_observerId, failedPartitions);
    }

    async Task Because()
    {
        _got = await _observerStateStorage.Get(_observerId);
        _all = await _observerStateStorage.GetAll();
    }

    async Task Destroy() => await _client.DropDatabaseAsync(_databaseName);

    [Fact] void should_get_the_observer() => _got.Identifier.ShouldEqual(_observerId);
    [Fact] void should_report_the_correct_failed_partition_count_from_get() => _got.FailedPartitionCount.ShouldEqual((FailedPartitionCount)PartitionCount);
    [Fact] void should_list_the_observer_through_get_all() => _all.ShouldContain(_ => _.Identifier == _observerId);
    [Fact] void should_report_the_correct_failed_partition_count_from_get_all() => _all.Single(_ => _.Identifier == _observerId).FailedPartitionCount.ShouldEqual((FailedPartitionCount)PartitionCount);
}
