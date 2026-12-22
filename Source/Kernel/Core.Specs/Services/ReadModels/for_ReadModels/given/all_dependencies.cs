// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Observation.Reducers.Clients;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Services.ReadModels.for_ReadModels.given;

/// <summary>
/// Base context that wires up all dependencies of the ReadModels gRPC service.
/// </summary>
public class all_dependencies : Specification
{
    protected IGrainFactory _grainFactory;
    protected IStorage _storage;
    protected IEventStoreStorage _eventStoreStorage;
    protected IEventStoreNamespaceStorage _namespaceStorage;
    protected ISinks _sinks;
    protected IReadModelReadBindings _readBindings;
    protected ISink _sink;
    protected IReadModel _readModel;
    protected IProjectionsManager _projectionsManager;
    protected IEnumerable<ProjectionDefinition> _projectionDefinitions;
    protected ReadModelDefinition _readModelDefinition;
    protected IExpandoObjectConverter _expandoObjectConverter;
    protected IJsonSchemaMetadataManager _complianceManager;
    protected IReadModelsCompliance _complianceHelper;
    protected IMaterializedReadModelStore _materializedReadModels;
    protected IEventCompliance _eventCompliance;
    protected IEventGenerationRelease _eventGenerationRelease;
    protected IReducerMediator _reducerMediator;
    protected IProjectionChangesetMediator _changesetMediator;
    protected ILocalSiloDetails _localSiloDetails;
    protected Contracts.ReadModels.IReadModels _service;

    void Establish()
    {
        _grainFactory = Substitute.For<IGrainFactory>();
        _storage = Substitute.For<IStorage>();

        _eventStoreStorage = Substitute.For<IEventStoreStorage>();
        _namespaceStorage = Substitute.For<IEventStoreNamespaceStorage>();
        _sinks = Substitute.For<ISinks>();
        _sink = Substitute.For<ISink>();
        _readModel = Substitute.For<IReadModel>();

        _readModelDefinition = new ReadModelDefinition(
            "test-read-model",
            "test-container",
            "Test Read Model",
            ReadModelOwner.None,
            ReadModelSource.Unknown,
            ReadModelObserverType.Projection,
            "test-observer",
            new SinkDefinition(SinkConfigurationId.None, SinkTypeId.None),
            new Dictionary<ReadModelGeneration, JsonSchema> { { (ReadModelGeneration)1, new JsonSchema() } },
            []);

        _storage.GetEventStore(Arg.Any<EventStoreName>()).Returns(_eventStoreStorage);
        _eventStoreStorage.GetNamespace(Arg.Any<EventStoreNamespaceName>()).Returns(_namespaceStorage);
        _namespaceStorage.Sinks.Returns(_sinks);
        _sinks.GetFor(Arg.Any<ReadModelDefinition>()).Returns(_sink);
        _readBindings = Substitute.For<IReadModelReadBindings>();
        _readBindings.Resolve(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<ReadModelDefinition>(), Arg.Any<ReadModelContainerName?>())
            .Returns(call => new ReadModelReadBinding(_sink, call.ArgAt<ReadModelContainerName?>(3)) { Lease = SinkProvenanceLease.Exempt });

        _readModel.GetDefinition().Returns(_readModelDefinition);
        _grainFactory.GetGrain<IReadModel>(Arg.Any<string>()).Returns(_readModel);
        _projectionDefinitions = [Cratis.Chronicle.Projections.for_ProjectionsManager.given.a_projections_manager_grain.CreateDefinition("test-observer", "test-read-model")];
        _projectionsManager = Substitute.For<IProjectionsManager>();
        _projectionsManager.GetProducersFor(Arg.Any<ReadModelIdentifier>(), Arg.Any<ProjectionId?>()).Returns(_ => Task.FromResult(_projectionDefinitions));
        _grainFactory.GetGrain<IProjectionsManager>(Arg.Any<string>()).Returns(_projectionsManager);

        _expandoObjectConverter = Substitute.For<IExpandoObjectConverter>();
        _complianceManager = Substitute.For<IJsonSchemaMetadataManager>();
        _reducerMediator = Substitute.For<IReducerMediator>();
        _changesetMediator = Substitute.For<IProjectionChangesetMediator>();
        _eventCompliance = Substitute.For<IEventCompliance>();
        _eventCompliance.ReleaseForDelivery(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<IDictionary<EventType, Cratis.Chronicle.Concepts.EventTypes.EventTypeSchema>>())
            .Returns(callInfo => Task.FromResult(callInfo.Arg<IEnumerable<AppendedEvent>>().ToArray()));
        _eventGenerationRelease = Substitute.For<IEventGenerationRelease>();
        _complianceHelper = Substitute.For<IReadModelsCompliance>();

        // The materialized store is exercised for real over the mocked sink and compliance helper — it is the
        // sink read plus the release pass, and specs assert on both through those mocks.
        _materializedReadModels = new MaterializedReadModelStore(_readBindings, _complianceHelper);

        _localSiloDetails = Substitute.For<ILocalSiloDetails>();
        _localSiloDetails.SiloAddress.Returns(SiloAddress.New(new IPEndPoint(IPAddress.Loopback, 11111), 0));

        // Mock the Release methods to return the input unchanged by default.
        _complianceHelper.Release(
            Arg.Any<EventStoreName>(),
            Arg.Any<EventStoreNamespaceName>(),
            Arg.Any<JsonSchema>(),
            Arg.Any<IEnumerable<ExpandoObject>>())
            .Returns(callInfo => Task.FromResult<IEnumerable<ExpandoObject>>(
                callInfo.ArgAt<IEnumerable<ExpandoObject>>(3).ToList()));

        _complianceHelper.Release(
            Arg.Any<EventStoreName>(),
            Arg.Any<EventStoreNamespaceName>(),
            Arg.Any<JsonSchema>(),
            Arg.Any<ExpandoObject>())
            .Returns(callInfo => Task.FromResult(callInfo.ArgAt<ExpandoObject>(3)));

        _complianceHelper.WithholdErased(
            Arg.Any<EventStoreName>(),
            Arg.Any<EventStoreNamespaceName>(),
            Arg.Any<JsonSchema>(),
            Arg.Any<string>(),
            Arg.Any<ExpandoObject>())
            .Returns(callInfo => Task.FromResult(callInfo.ArgAt<ExpandoObject>(4)));

        ConfigureJsonCompliance();

        _service = CreateService(Substitute.For<IReadModelSinkProvenance>());
    }

    private protected ReadModels CreateService(IReadModelSinkProvenance provenance) => new(
        _grainFactory,
        _storage,
        _readBindings,
        _expandoObjectConverter,
        _reducerMediator,
        _changesetMediator,
        _localSiloDetails,
        _complianceHelper,
        _materializedReadModels,
        new JsonSerializerOptions(),
        NamespaceCasingContext.Create(),
        provenance,
        _eventCompliance,
        _eventGenerationRelease);

    void ConfigureJsonCompliance()
    {
        _complianceHelper.ReleaseJson(
            Arg.Any<EventStoreName>(),
            Arg.Any<EventStoreNamespaceName>(),
            Arg.Any<JsonSchema>(),
            Arg.Any<JsonObject>())
            .Returns(callInfo => Task.FromResult(callInfo.ArgAt<JsonObject>(3)));

        _complianceHelper.ReleaseJson(
            Arg.Any<EventStoreName>(),
            Arg.Any<EventStoreNamespaceName>(),
            Arg.Any<JsonSchema>(),
            Arg.Any<JsonObject>(),
            Arg.Any<string?>(),
            Arg.Any<IReadOnlyDictionary<string, string>>())
            .Returns(callInfo => Task.FromResult(callInfo.ArgAt<JsonObject>(3)));
    }
}
