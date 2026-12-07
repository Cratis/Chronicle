// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Storage.MongoDB;
using Cratis.Chronicle.Storage.Observation;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Driver;
using MongoObserverState = Cratis.Chronicle.Storage.MongoDB.Observation.ObserverState;
using MongoObserverStateStorage = Cratis.Chronicle.Storage.MongoDB.Observation.ObserverStateStorage;

namespace Cratis.Chronicle.Observation.for_Observer.when_writing_state;

public class and_recording_storage_results : Specification
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_not_count_a_rejected_or_faulted_save(bool throws)
    {
        var storage = Substitute.For<Storage.IStorage>();
        var key = new ObserverKey("observer", EventStoreName.NotSet, EventStoreNamespaceName.NotSet, EventSequenceId.Log);
        var state = new ObserverState { Identifier = key.ObserverId };
        var observers = storage.GetEventStore(key.EventStore).GetNamespace(key.Namespace).Observers;
        observers.Get(key.ObserverId).Returns(state);
        observers.Save(state, key.EventSequenceId, ObserverStateRevision.Absent).Returns(throws
            ? Task.FromException<ObserverStateSaveResult>(new TimeoutException())
            : Task.FromResult(ObserverStateSaveResult.OwnedByAnother));
        using var measurements = new given.observer_state_write_measurements(MetricNames.Legacy);
        var provider = new ObserverStateGrainStorageProvider(storage, NullLogger<ObserverStateGrainStorageProvider>.Instance, measurements.CreateMetricSet());
        await measurements.Capture(async () =>
        {
            var exception = await Catch.Exception(() => provider.WriteStateAsync(nameof(ObserverState), GrainId.Create("observer", key.ToString()), new GrainState<ObserverState>(state)));
            if (throws) exception.ShouldBeOfExactType<TimeoutException>();
            else exception.ShouldBeOfExactType<ObserverKeyDoesNotMatchDefinition>();
        });

        measurements.SnapshotCauses.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(0, MetricNames.Convention)]
    [InlineData(1, MetricNames.Convention)]
    [InlineData(1, MetricNames.Legacy)]
    public async Task should_count_only_matched_mongo_updates_separately_from_snapshots(int matched, MetricNames names)
    {
        var database = Substitute.For<IEventStoreNamespaceDatabase>();
        var collection = Substitute.For<IMongoCollection<MongoObserverState>>();
        database.GetObserverStateCollection().Returns(collection);
        collection.UpdateOneAsync(Arg.Any<FilterDefinition<MongoObserverState>>(), Arg.Any<UpdateDefinition<MongoObserverState>>(), Arg.Any<UpdateOptions>(), Arg.Any<CancellationToken>())
            .Returns(new UpdateResult.Acknowledged(matched, matched, null));
        using var measurements = new given.observer_state_write_measurements(names);
        var storage = MongoObserverStateStorage.CreateFactory(measurements.CreateMetricSet())(database);
        await measurements.Capture(async () =>
        {
            await storage.SaveRunningStateChangedAt("observer", DateTimeOffset.UnixEpoch, EventSequenceId.Log);
            await storage.SaveLastSeenAt("observer", DateTimeOffset.UnixEpoch, EventSequenceId.Log);
            await storage.ClaimOwnership("observer", EventSequenceId.Log);
        });

        measurements.SnapshotCauses.ShouldBeEmpty();
        measurements.DirectWriteKinds.ShouldEqual<string>(matched == 1 ? new[] { "running_state_changed_at", "last_seen", "ownership_claim" } : []);
    }
}
