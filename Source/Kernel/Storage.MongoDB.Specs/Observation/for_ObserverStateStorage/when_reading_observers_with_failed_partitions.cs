// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Storage.MongoDB.Observation.for_ObserverStateStorage;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class when_reading_observers_with_failed_partitions(ReplicaSetMongoDBFixture fixture) : given.a_real_observer_state_storage(fixture)
{
    static readonly ObserverId _withSeveralFailures = "several-failures";
    static readonly ObserverId _withOneFailure = "one-failure";
    static readonly ObserverId _withoutFailures = "no-failures";
    static readonly ObserverId[] _observerIds = [_withSeveralFailures, _withOneFailure, _withoutFailures];

    FailedPartitionCount _countForOneObserver;
    IReadOnlyDictionary<ObserverId, FailedPartitionCount> _counts;

    async Task Establish()
    {
        foreach (var observerId in _observerIds)
        {
            await _storage.Save(new() { Identifier = observerId, FailedPartitionCount = 42 }, EventSequenceId.Log, ObserverStateRevision.Absent);
        }

        await SaveFailures(_withSeveralFailures, 3);
        await SaveFailures(_withOneFailure, 1);
    }

    async Task Because()
    {
        _countForOneObserver = (await _storage.Get(_withOneFailure)).FailedPartitionCount;
        _counts = (await _storage.GetAll()).ToDictionary(_ => _.Identifier, _ => _.FailedPartitionCount);
    }

    [Fact] void should_only_count_failures_for_the_requested_observer() => _countForOneObserver.ShouldEqual((FailedPartitionCount)1);
    [Fact] void should_replace_each_stored_count_with_its_live_count() => _observerIds.Select(id => _counts[id].Value).ShouldEqual([3, 1, 0]);

    Task SaveFailures(ObserverId observerId, int count)
    {
        var failedPartitions = new FailedPartitions();
        for (var index = 0; index < count; index++)
        {
            failedPartitions.RegisterAttempt((Key)$"partition-{index}", (ulong)index, ["failure"], string.Empty).ObserverId = observerId;
        }

        return _failedPartitionStorage.Save(observerId, failedPartitions);
    }
}
