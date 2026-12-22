// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Net;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Projections.Engine.DeclarationLanguage;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Observation;
using Microsoft.Extensions.Logging;
using Orleans.Core;
using Orleans.TestKit;

namespace Cratis.Chronicle.Projections.for_ProjectionsManager.given;

public class a_projections_manager_grain : Specification
{
    protected const string EventStore = "the-event-store";

    protected ProjectionsManager _grain;
    protected ILogger<ProjectionsManager> _logger;
    protected TestKitSilo _silo;
    protected IProjectionsServiceClient _projectionsServiceClient;
    protected IProjectionDefinitionComparer _definitionComparer;
    protected ILanguageService _languageService = Substitute.For<ILanguageService>();
    protected IProjection _projectionGrain;
    protected IProjectionFactory _projectionFactory;
    protected Engine.IProjection _engineProjection;
    protected AdvancingClock _clock;
    protected ISubscriptionAdmission _throttle;
    protected IReadModelsManager _readModelsManager;
    protected Observation.IObserver _observerGrain;
    protected readonly Dictionary<string, Observation.IObserver> _observersByKey = [];
    protected INamespaces _namespaces;
    protected Choreography.Jobs.IJobsManager _jobsManager;
    protected Recommendations.IRecommendationsManager _recommendationsManager;
    protected IFailedPartitionsStorage _failedPartitionsStorage;
    protected Storage.IStorage _rootStorage;
    protected Storage.IEventStoreStorage _eventStoreStorage;
    protected ProjectionsManagerState _state;
    protected IStorage<ProjectionsManagerState> _stateStorage;
    protected IObserverStateStorage _observerStates;
    protected IEnumerable<ReadModelDefinition> _readModelDefinitions = [];
    protected IReadModelSinkProvenance _provenance;
    protected IClusterMembershipService _clusterMembership;
    protected ClusterMembershipSnapshot _membership;
    protected static readonly SiloAddress _otherSilo = SiloAddress.New(new IPEndPoint(IPAddress.Loopback, 11112), 1);

    async Task Establish()
    {
        _silo = new TestKitSilo();
        _throttle = CreateThrottle();
        _logger = Substitute.For<ILogger<ProjectionsManager>>();
        _logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);

        _definitionComparer = Substitute.For<IProjectionDefinitionComparer>();

        var engineProjection = _engineProjection = Substitute.For<Engine.IProjection>();
        engineProjection.EventTypes.Returns([]);
        engineProjection.IsEventSourceKeyed.Returns(true);
        var projectionFactory = _projectionFactory = Substitute.For<IProjectionFactory>();
        projectionFactory
            .Create(
                Arg.Any<EventStoreName>(),
                Arg.Any<EventStoreNamespaceName>(),
                Arg.Any<ProjectionDefinition>(),
                Arg.Any<ReadModelDefinition>())
            .Returns(engineProjection);

        _clock = new AdvancingClock();

        _projectionsServiceClient = Substitute.For<IProjectionsServiceClient>();
        _projectionsServiceClient
            .Register(Arg.Any<EventStoreName>(), Arg.Any<IEnumerable<ProjectionDefinition>>())
            .Returns(Task.FromResult(Monads.Result<ProjectionRegistrationError>.Success()));

        _rootStorage = Substitute.For<Storage.IStorage>();
        var eventStoreStorage = _eventStoreStorage = Substitute.For<Storage.IEventStoreStorage>();
        _rootStorage.GetEventStore(Arg.Any<EventStoreName>()).Returns(eventStoreStorage);
        eventStoreStorage.EventTypes.GetLatestForAllEventTypes().Returns([]);
        eventStoreStorage.Projections.TrySetVersion(Arg.Any<ProjectionId>(), Arg.Any<string?>(), Arg.Any<string?>()).Returns(true);
        var namespaceStorage = Substitute.For<Storage.IEventStoreNamespaceStorage>();
        eventStoreStorage.GetNamespace(Arg.Any<EventStoreNamespaceName>()).Returns(namespaceStorage);
        _failedPartitionsStorage = Substitute.For<IFailedPartitionsStorage>();
        namespaceStorage.FailedPartitions.Returns(_failedPartitionsStorage);
        _observerStates = namespaceStorage.Observers;
        _provenance = CreateProvenance(_rootStorage);

        AddClusterMembership();

        _namespaces = Substitute.For<INamespaces>();
        _namespaces.GetAll().Returns([EventStoreNamespaceName.Default]);

        _readModelsManager = Substitute.For<IReadModelsManager>();
        _readModelsManager.GetDefinitions().Returns(_ => Task.FromResult(_readModelDefinitions));

        _projectionGrain = Substitute.For<IProjection>();

        _observerGrain = Substitute.For<Observation.IObserver>();
        _observerGrain.IsSubscribed().Returns(true);
        _observerGrain.IsSubscriptionEstablished().Returns(true);
        _observerGrain.GetState().Returns(new ObserverState());

        _jobsManager = Substitute.For<Choreography.Jobs.IJobsManager>();
        _jobsManager.GetAllJobs().Returns(ImmutableList<Choreography.Storage.Jobs.JobState>.Empty);

        _recommendationsManager = Substitute.For<Recommendations.IRecommendationsManager>();

        _state = new ProjectionsManagerState();
        _stateStorage = Substitute.For<IStorage<ProjectionsManagerState>>();
        _stateStorage.State = _state;
        _grain = await ActivateManager(_silo, _stateStorage);
    }

    /// <summary>
    /// Activates a manager against the fixture's dependencies, with separate storage state for each activation.
    /// </summary>
    /// <param name="silo">The activation's independent test silo.</param>
    /// <param name="stateStorage">The loaded manager state storage.</param>
    /// <returns>The active manager.</returns>
    protected async Task<ProjectionsManager> ActivateManager(TestKitSilo silo, IStorage<ProjectionsManagerState> stateStorage)
    {
        silo.AddService(_throttle);
        silo.AddService(_logger);
        silo.AddService(_definitionComparer);
        silo.AddService(_projectionFactory);
        silo.AddService<TimeProvider>(_clock);
        silo.AddService(_projectionsServiceClient);
        silo.AddService(_languageService);
        silo.AddService(_rootStorage);
        silo.AddService(_provenance);
        var siloDetails = Substitute.For<ILocalSiloDetails>();
        siloDetails.SiloAddress.Returns(SiloAddress.Zero);
        silo.AddService(siloDetails);
        silo.AddProbe(_ => _namespaces);
        silo.AddProbe(_ => _readModelsManager);
        silo.AddProbe(_ => _projectionGrain);
        silo.AddProbe(key => _observersByKey.TryGetValue(key.ToString(), out var observer) ? observer : _observerGrain);
        silo.AddProbe(_ => _jobsManager);
        silo.AddProbe(_ => _recommendationsManager);
        silo.AddService(_clusterMembership);
        silo.Options.StorageFactory = _ => stateStorage;

        if (CreateDormantObservers() is { } dormant)
        {
            silo.AddService(dormant);
        }

        if (CreateOptions() is { } options)
        {
            silo.AddService(Microsoft.Extensions.Options.Options.Create(options));
        }

        return await silo.CreateGrainAsync<ProjectionsManager>(EventStore);
    }

    /// <summary>
    /// Creates the options the manager runs with, or none when it should run with the defaults.
    /// </summary>
    /// <returns>The <see cref="Configuration.ChronicleOptions"/>, or null.</returns>
    protected virtual Configuration.ChronicleOptions? CreateOptions() => null;

    /// <summary>
    /// Creates the dormant observers the manager asks, or none when it should ask its observers as before.
    /// </summary>
    /// <returns>The <see cref="Observation.IDormantObservers"/>, or null.</returns>
    protected virtual Observation.IDormantObservers? CreateDormantObservers() => null;

    /// <summary>
    /// Changes the status of a silo in the membership the manager sees.
    /// </summary>
    /// <param name="silo">The silo whose status changes.</param>
    /// <param name="status">The new status.</param>
    protected void SiloChanged(SiloAddress silo, SiloStatus status) =>
        _membership = new ClusterMembershipSnapshot(
            _membership.Members.SetItem(silo, new ClusterMember(silo, status, silo.ToString())),
            new MembershipVersion(_membership.Version.Value + 1));

    internal static ProjectionDefinition CreateDefinition(ProjectionId identifier, ReadModelIdentifier readModel) => new(
        ProjectionOwner.Client,
        EventSequenceId.Log,
        identifier,
        readModel,
        true,
        true,
        new JsonObject(),
        new Dictionary<EventType, FromDefinition>(),
        new Dictionary<EventType, JoinDefinition>(),
        new Dictionary<PropertyPath, ChildrenDefinition>(),
        [],
        new FromEveryDefinition(new Dictionary<PropertyPath, string>(), false),
        new Dictionary<EventType, RemovedWithDefinition>(),
        new Dictionary<EventType, RemovedWithJoinDefinition>());

    internal static ReadModelDefinition CreateReadModelDefinition(ReadModelIdentifier identifier, string? containerName = null) => new(
        identifier,
        containerName ?? "TheReadModel",
        "TheReadModel",
        ReadModelOwner.Client,
        ReadModelSource.Code,
        ReadModelObserverType.Projection,
        ReadModelObserverIdentifier.Unspecified,
        SinkDefinition.None,
        new Dictionary<ReadModelGeneration, JsonSchema>(),
        []);

    /// <summary>
    /// Creates provenance for this independent fixture.
    /// </summary>
    /// <param name="storage">The fixture's backing storage.</param>
    /// <returns>The fixture's sink provenance.</returns>
    protected virtual IReadModelSinkProvenance CreateProvenance(Storage.IStorage storage) => Substitute.For<IReadModelSinkProvenance>();

    /// <summary>
    /// Creates admission for this independent fixture.
    /// </summary>
    /// <returns>The activation's host admission gate.</returns>
    protected virtual ISubscriptionAdmission CreateThrottle() => new SubscriptionAdmission(8, Environment.ProcessorCount);

    void AddClusterMembership()
    {
        _clusterMembership = Substitute.For<IClusterMembershipService>();
        _membership = new ClusterMembershipSnapshot(
            ImmutableDictionary<SiloAddress, ClusterMember>.Empty
                .Add(SiloAddress.Zero, new ClusterMember(SiloAddress.Zero, SiloStatus.Active, "zero"))
                .Add(_otherSilo, new ClusterMember(_otherSilo, SiloStatus.Active, "other")),
            new MembershipVersion(1));
        _clusterMembership.CurrentSnapshot.Returns(_ => _membership);
    }
}
