// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks;
using Orleans.TestKit;
using Orleans.TestKit.Storage;

namespace Cratis.Chronicle.ReadModels.for_ReadModelReplayManager.given;

public class a_read_model_replay_manager : Specification
{
    protected static readonly DateTimeOffset _firstStarted = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    protected TestKitSilo _silo = new();
    protected TestStorageStats _storageStats;
    protected ReadModelReplayManager _manager;
    protected global::Orleans.Core.IStorage<ReadModelReplayManagerState> _stateStorage;
    protected ReadModelOccurrence[] _seeded = [];
    protected ISinks _sinks;
    protected ISink _sink;

    protected virtual IEnumerable<ReadModelOccurrence> OccurrencesToSeed => [];
    protected virtual SinkTypeId SinkType => WellKnownSinkTypes.MongoDB;

    protected static ReadModelOccurrence OccurrenceStartedAt(int daysAfterFirst) => new(
        "some-observer",
        _firstStarted.AddDays(daysAfterFirst),
        new ReadModelType("totals", ReadModelGeneration.First),
        "totals",
        $"totals-revert-{daysAfterFirst}");

    protected static ReplayContext ReplayStartedAt(int daysAfterFirst) => new(
        new ReadModelType("totals", ReadModelGeneration.First),
        "totals",
        $"totals-revert-{daysAfterFirst}",
        _firstStarted.AddDays(daysAfterFirst));

    protected void ContainerIs(int daysAfterFirst, ContainerPresence presence) =>
        _sink.GetContainerPresence($"totals-revert-{daysAfterFirst}").Returns(presence);

    async Task Establish()
    {
        var key = new ReadModelReplayManagerGrainKey("some-event-store", "default", "totals");
        var readModel = new ReadModelDefinition(
            key.ReadModel,
            "totals",
            "Totals",
            ReadModelOwner.None,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            "some-observer",
            new SinkDefinition(SinkConfigurationId.None, SinkType),
            new Dictionary<ReadModelGeneration, JsonSchema> { { ReadModelGeneration.First, new JsonSchema() } },
            []);
        var storage = Substitute.For<IStorage>();
        var eventStoreStorage = Substitute.For<IEventStoreStorage>();
        var namespaceStorage = Substitute.For<IEventStoreNamespaceStorage>();
        var readModels = Substitute.For<IReadModelDefinitionsStorage>();
        _sinks = Substitute.For<ISinks>();
        _sink = Substitute.For<ISink>();
        storage.GetEventStore(key.EventStore).Returns(eventStoreStorage);
        eventStoreStorage.GetNamespace(key.Namespace).Returns(namespaceStorage);
        eventStoreStorage.ReadModels.Returns(readModels);
        namespaceStorage.Sinks.Returns(_sinks);
        readModels.Get(key.ReadModel).Returns(readModel);
        _sinks.GetWithoutProvisioning(readModel).Returns(_sink);
        _silo.AddService(storage);

        _seeded = OccurrencesToSeed.ToArray();
        _stateStorage = _silo.StorageManager.GetStorage<ReadModelReplayManagerState>(typeof(ReadModelReplayManager).FullName!);
        _stateStorage.State = new ReadModelReplayManagerState { Occurrences = _seeded.ToList() };
        _manager = await _silo.CreateGrainAsync<ReadModelReplayManager>(key);
        _storageStats = _silo.StorageStats<ReadModelReplayManager, ReadModelReplayManagerState>();
    }
}
