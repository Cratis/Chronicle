// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.ReadModels.for_ReadModelReplayManagerStorageProvider.given;

public class a_removed_occurrence : Specification
{
    protected ReadModelReplayManagerStorageProvider _provider;
    protected IStorage _storage;
    protected IEventStoreStorage _eventStoreStorage;
    protected IEventStoreNamespaceStorage _eventStoreNamespaceStorage;
    protected IReadModelDefinitionsStorage _readModelDefinitionsStorage;
    protected IReplayedReadModelsStorage _replayedReadModelsStorage;
    protected ISinks _sinks;
    protected ISink _sink;
    protected ReadModelReplayManagerGrainKey _key;
    protected ReadModelOccurrence _removedOccurrence;
    protected IGrainState<ReadModelReplayManagerState> _state;
    protected ReadModelDefinition _readModelDefinition;

    void Establish()
    {
        _storage = Substitute.For<IStorage>();
        _eventStoreStorage = Substitute.For<IEventStoreStorage>();
        _eventStoreNamespaceStorage = Substitute.For<IEventStoreNamespaceStorage>();
        _readModelDefinitionsStorage = Substitute.For<IReadModelDefinitionsStorage>();
        _replayedReadModelsStorage = Substitute.For<IReplayedReadModelsStorage>();
        _sinks = Substitute.For<ISinks>();
        _sink = Substitute.For<ISink>();
        _provider = new(_storage);

        _key = new("TheEventStore", "TheNamespace", "TheReadModel");
        _removedOccurrence = new(
            (ObserverId)"TheObserver",
            DateTimeOffset.UtcNow,
            new(_key.ReadModel, ReadModelGeneration.First),
            "TheReadModel",
            "TheReadModel-20260516110000");
        _state = new GrainState<ReadModelReplayManagerState>
        {
            State = new()
            {
                RemovedOccurrences = [_removedOccurrence]
            }
        };

        _readModelDefinition = Definition(_key.ReadModel, "TheReadModel");

        _storage.GetEventStore(_key.EventStore).Returns(_eventStoreStorage);
        _eventStoreStorage.GetNamespace(_key.Namespace).Returns(_eventStoreNamespaceStorage);
        _eventStoreStorage.ReadModels.Returns(_readModelDefinitionsStorage);
        _eventStoreNamespaceStorage.ReplayedReadModels.Returns(_replayedReadModelsStorage);
        _eventStoreNamespaceStorage.Sinks.Returns(_sinks);
        _readModelDefinitionsStorage.Get(_key.ReadModel).Returns(_readModelDefinition);
        _readModelDefinitionsStorage.GetAll().Returns([_readModelDefinition]);
        _sinks.GetFor(_readModelDefinition).Returns(_sink);
    }

    protected static ReadModelDefinition Definition(ReadModelIdentifier identifier, ReadModelContainerName containerName) => new(
        identifier,
        containerName,
        "The Read Model",
        ReadModelOwner.None,
        ReadModelSource.Code,
        ReadModelObserverType.Projection,
        "TheProjection",
        new SinkDefinition(SinkConfigurationId.None, WellKnownSinkTypes.MongoDB),
        new Dictionary<ReadModelGeneration, JsonSchema>
        {
            { ReadModelGeneration.First, new JsonSchema() }
        },
        []);
}
