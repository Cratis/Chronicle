// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Federation.given;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Projections.Engine.Pipelines;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Namespaces;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging;
using Orleans.TestKit;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.given;

public class a_read_models_manager : Specification
{
    protected TestKitSilo _silo = new();
    protected ReadModelsManager _manager;
    protected IReadModel _readModelGrain;
    protected IProjectionsManager _projectionsManagerGrain;
    protected INamespaces _namespacesGrain;
    protected IProjectionPipelineManager _projectionPipelines;
    protected ISinkChangeReplays _sinkChangeReplays;
    protected IReadModelAnnouncer _announcer;
    protected IReadModelSinkProvenance _provenance;
    protected IReadModelDefinitionsStorage _readModelsStorage;
    protected INamespaceStorage _namespacesStorage;
    protected readonly CapturingLogger<ReadModelsManager> _logger = new();
    protected IEventStoreStorage _eventStoreStorage;

    protected static readonly EventStoreName _eventStore = "some-event-store";

    protected virtual ISinkConfigurations SinkConfigurations => DefaultSinkConfigurations.Instance;
    protected virtual IEnumerable<ReadModelDefinition> PersistedDefinitions => [];

    async Task Establish()
    {
        _readModelGrain = Substitute.For<IReadModel>();
        _silo.AddProbe(_ => _readModelGrain);

        _projectionsManagerGrain = Substitute.For<IProjectionsManager>();
        _projectionsManagerGrain.GetProjectionDefinitions().Returns([]);
        _silo.AddProbe(_ => _projectionsManagerGrain);

        _namespacesGrain = Substitute.For<INamespaces>();
        _namespacesGrain.GetAll().Returns([(EventStoreNamespaceName)"default"]);
        _silo.AddProbe(_ => _namespacesGrain);

        _projectionPipelines = Substitute.For<IProjectionPipelineManager>();
        _silo.AddService(_projectionPipelines);
        _silo.AddService(SinkConfigurations);
        var storage = Substitute.For<IStorage>();
        var eventStoreStorage = Substitute.For<IEventStoreStorage>();
        _eventStoreStorage = eventStoreStorage;
        storage.GetEventStore(_eventStore).Returns(eventStoreStorage);
        _readModelsStorage = Substitute.For<IReadModelDefinitionsStorage>();
        _namespacesStorage = Substitute.For<INamespaceStorage>();
        eventStoreStorage.ReadModels.Returns(_readModelsStorage);
        eventStoreStorage.Namespaces.Returns(_namespacesStorage);
        _silo.AddService(storage);

        _provenance = Substitute.For<IReadModelSinkProvenance>();
        _silo.AddService(_provenance);
        _sinkChangeReplays = Substitute.For<ISinkChangeReplays>();
        _sinkChangeReplays.Request(Arg.Any<EventStoreName>(), Arg.Any<ReadModelIdentifier>())
            .Returns(call => new SinkChangeReplay(call.ArgAt<EventStoreName>(0), call.ArgAt<ReadModelIdentifier>(1), []));
        _silo.AddService(_sinkChangeReplays);
        _announcer = Substitute.For<IReadModelAnnouncer>();
        _announcer.Announce(Arg.Any<EventStoreName>(), Arg.Any<IEnumerable<ReadModelIdentifier>>()).Returns([]);
        _silo.AddService(_announcer);
        _silo.AddService<ILogger<ReadModelsManager>>(_logger);

        _silo.StorageManager.GetStorage<ReadModelsManagerState>(typeof(ReadModelsManager).FullName!).State = new() { ReadModels = PersistedDefinitions };
        _manager = await _silo.CreateGrainAsync<ReadModelsManager>(_eventStore.Value);
    }

    protected internal static ProjectionDefinition ProjectionTargeting(ProjectionId identifier, ReadModelIdentifier readModel) => new(
        ProjectionOwner.Client,
        Concepts.EventSequences.EventSequenceId.Log,
        identifier,
        readModel,
        true,
        true,
        new System.Text.Json.Nodes.JsonObject(),
        new Dictionary<Concepts.Events.EventType, FromDefinition>(),
        new Dictionary<Concepts.Events.EventType, JoinDefinition>(),
        new Dictionary<Properties.PropertyPath, ChildrenDefinition>(),
        [],
        new FromEveryDefinition(new Dictionary<Properties.PropertyPath, string>(), false),
        new Dictionary<Concepts.Events.EventType, RemovedWithDefinition>(),
        new Dictionary<Concepts.Events.EventType, RemovedWithJoinDefinition>());

    protected internal static ReadModelDefinition DefinitionFor(ReadModelIdentifier identifier, ReadModelDisplayName displayName) => new(
        identifier,
        identifier.Value,
        displayName,
        ReadModelOwner.None,
        ReadModelSource.Unknown,
        ReadModelObserverType.NotSet,
        ReadModelObserverIdentifier.Unspecified,
        SinkDefinition.None,
        new Dictionary<ReadModelGeneration, Schemas.JsonSchema>(),
        []);
}
