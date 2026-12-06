// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using System.Text.Json.Nodes;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Patching;
using Cratis.Chronicle.Captures;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Reactors;
using Cratis.Chronicle.Concepts.Observation.Reducers;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.Projections.Generations.Enablement;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventTypes;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Observation.Reactors.Kernel;
using Cratis.Chronicle.Observation.Webhooks;
using Cratis.Chronicle.Patterns;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Projections.Kernel;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Setup;
using Cratis.Chronicle.Setup.Authentication;
using Cratis.Chronicle.Setup.Execution;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Chronicle.Storage.Observation.Reactors;
using Cratis.Chronicle.Storage.Observation.Reducers;
using ProjectionRegistrationError = Cratis.Chronicle.Projections.Engine.ProjectionRegistrationError;

namespace Orleans.Hosting.for_ChronicleServerStartupTask.given;

public class a_startup_task : Specification
{
    private protected ChronicleServerStartupTask _startupTask = null!;
    protected IKernelProjectionRegistrationRetries _kernelProjectionRetries = null!;
    protected IStorage _storage = null!;
    protected IEventTypes _eventTypes = null!;
    protected IReactors _reactors = null!;
    protected IPatternCapture _patternCapture = null!;
    protected IProjectionsServiceClient _projectionsServiceClient = null!;
    protected IKernelProjections _kernelProjections = null!;
    protected IGrainFactory _grainFactory = null!;
    IAuthenticationService _authenticationService = null!;
    protected IStorageErrorClassifier _storageErrorClassifier = null!;
    protected IBusySilos _busySilos = null!;
    protected bool _bootstrapClientsEnsured;
    protected IEventStoreStorage _eventStoreStorage = null!;
    protected IEventStoreStorage _systemStoreStorage = null!;
    protected IEventStoreNamespaceStorage _namespaceStorage = null!;
    protected IEventStoreNamespaceStorage _systemNamespaceStorage = null!;
    protected IObserverStateStorage _observerStateStorage = null!;
    protected IReactorDefinitionsStorage _reactorDefinitionsStorage = null!;
    protected IReducerDefinitionsStorage _reducerDefinitionsStorage = null!;
    protected IPatchRunner _patchRunner = null!;
    readonly an_immediate_time_provider _timeProvider = new();
    protected IClusterReleases _clusterReleases = null!;
    readonly List<string> _logMessages = [];
    readonly List<StartupLogEntry> _logEntries = [];
    protected INamespaces _systemNamespaces = null!;
    protected INamespaces _namespaces = null!;
    protected IEventStoreSubscriptionsManager _eventStoreSubscriptionsManager = null!;
    protected IReadModelsManager _readModelsManager = null!;
    protected IProjectionsManager _projectionsManager = null!;
    protected IWebhooks _webhooksManager = null!;
    protected ICapturesManager _capturesManager = null!;
    protected IJobsManager _jobsManager = null!;
    protected IEventSequences _eventSequences = null!;
    protected IObserver _reducerObserver = null!;
    protected IObserver _reactorObserver = null!;
    protected EventStoreName _eventStore;
    protected EventStoreNamespaceName _namespace;
    protected ObserverKey _reducerObserverKey = ObserverKey.NotSet;
    protected ObserverKey _reactorObserverKey = ObserverKey.NotSet;

    protected IEnumerable<string> LogMessages => _logMessages;

    protected IEnumerable<StartupLogEntry> LogEntries => _logEntries;

    protected virtual Cratis.Chronicle.Configuration.ChronicleOptions ServerOptions => new();

    protected virtual TimeSpan? JobRecoveryBudget => Timeout.InfiniteTimeSpan;

    protected IReadOnlyList<TimeSpan> RequestedDelays => _timeProvider.Delays;

    protected virtual TimeProvider GetTimeProvider() => _timeProvider;

    private protected virtual StartupMetrics? CreateStartupMetrics() => null;

    void EstablishStartupTask()
    {
        _startupTask = new(
            _storage,
            _eventTypes,
            _reactors,
            _patternCapture,
            _projectionsServiceClient,
            _kernelProjections,
            _grainFactory,
            _authenticationService,
            _storageErrorClassifier,
            _patchRunner,
            _clusterReleases,
            _kernelProjectionRetries,
            _busySilos,
            Microsoft.Extensions.Options.Options.Create(ServerOptions),
            new StartupLogger(_logMessages, _logEntries),
            GetTimeProvider(),
            jobRecoveryBudget: JobRecoveryBudget,
            startupMetrics: CreateStartupMetrics());
    }

    void Establish()
    {
        _storage = Substitute.For<IStorage>();
        _eventTypes = Substitute.For<IEventTypes>();
        _reactors = Substitute.For<IReactors>();
        _reactors.DiscoverAndRegister(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<CancellationToken>())
            .Returns(call => _reactors.DiscoverAndRegister(call.ArgAt<EventStoreName>(0), call.ArgAt<EventStoreNamespaceName>(1)));
        _patternCapture = Substitute.For<IPatternCapture>();
        _projectionsServiceClient = Substitute.For<IProjectionsServiceClient>();
        _kernelProjections = Substitute.For<IKernelProjections>();
        _kernelProjectionRetries = Substitute.For<IKernelProjectionRegistrationRetries>();
        _grainFactory = Substitute.For<IGrainFactory>();
        _authenticationService = new TestAuthenticationService(() => _bootstrapClientsEnsured = true);
        _storageErrorClassifier = Substitute.For<IStorageErrorClassifier>();
        _busySilos = Substitute.For<IBusySilos>();
        _busySilos.FindBusySilo(Arg.Any<Exception>()).Returns((BusySilo?)null);
        _eventStoreStorage = Substitute.For<IEventStoreStorage>();
        _namespaceStorage = Substitute.For<IEventStoreNamespaceStorage>();
        _systemNamespaceStorage = Substitute.For<IEventStoreNamespaceStorage>();
        _observerStateStorage = Substitute.For<IObserverStateStorage>();
        _reactorDefinitionsStorage = Substitute.For<IReactorDefinitionsStorage>();
        _reducerDefinitionsStorage = Substitute.For<IReducerDefinitionsStorage>();
        _patchRunner = Substitute.For<IPatchRunner>();
        _clusterReleases = Substitute.For<IClusterReleases>();
        _clusterReleases.Summarize().Returns(new ClusterReleaseSummary([], 0, 0));
        _systemNamespaces = Substitute.For<INamespaces>();
        _namespaces = Substitute.For<INamespaces>();
        _eventStoreSubscriptionsManager = Substitute.For<IEventStoreSubscriptionsManager>();
        _readModelsManager = Substitute.For<IReadModelsManager>();
        _projectionsManager = Substitute.For<IProjectionsManager>();
        _webhooksManager = Substitute.For<IWebhooks>();
        _capturesManager = Substitute.For<ICapturesManager>();
        _jobsManager = Substitute.For<IJobsManager>();
        _eventSequences = Substitute.For<IEventSequences>();
        _reducerObserver = Substitute.For<IObserver>();
        _reactorObserver = Substitute.For<IObserver>();

        _eventStore = "event-store";
        _namespace = "namespace";
        _reducerObserverKey = new ObserverKey("reducer", _eventStore, _namespace, EventSequenceId.Log);
        _reactorObserverKey = new ObserverKey("reactor", _eventStore, _namespace, EventSequenceId.Log);

        EstablishStartupTask();

        _storage.ReadGenerationFloors(Arg.Any<CancellationToken>()).Returns(Task.FromResult<IReadOnlyDictionary<EventStoreName, GenerationFloor>>(new Dictionary<EventStoreName, GenerationFloor>()));
        _storage.GetEventStores().Returns(Task.FromResult<IEnumerable<EventStoreName>>([_eventStore]));
        _storage.GetEventStore(_eventStore).Returns(_eventStoreStorage);
        _systemStoreStorage = Substitute.For<IEventStoreStorage>();
        _storage.GetEventStore(EventStoreName.System).Returns(_systemStoreStorage);
        _systemStoreStorage.GetNamespace(EventStoreNamespaceName.Default).Returns(_systemNamespaceStorage);

        _eventStoreStorage.GetNamespace(_namespace).Returns(_namespaceStorage);
        _eventStoreStorage.Reactors.Returns(_reactorDefinitionsStorage);
        _eventStoreStorage.Reducers.Returns(_reducerDefinitionsStorage);
        _namespaceStorage.HasData().Returns(Task.FromResult(false));
        _namespaceStorage.HasPersistedState().Returns(Task.FromResult(true));
        _namespaceStorage.Observers.Returns(_observerStateStorage);
        _observerStateStorage.GetAll().Returns(Task.FromResult<IEnumerable<ObserverState>>([]));
        _reactorDefinitionsStorage.GetAll().Returns(Task.FromResult<IEnumerable<ReactorDefinition>>([]));
        _reducerDefinitionsStorage.GetAll().Returns(Task.FromResult<IEnumerable<ReducerDefinition>>([]));

        _patchRunner.ApplyPatches(Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        _systemNamespaces.EnsureDefault().Returns(Task.CompletedTask);
        _namespaces.EnsureDefault().Returns(Task.CompletedTask);
        _eventStoreSubscriptionsManager.Ensure().Returns(Task.CompletedTask);
        _readModelsManager.Ensure().Returns(Task.CompletedTask);
        _projectionsManager.Ensure().Returns(Task.CompletedTask);
        _projectionsManager.GetProjectionDefinitions().Returns(Task.FromResult<IEnumerable<ProjectionDefinition>>([]));
        _webhooksManager.Ensure().Returns(Task.CompletedTask);
        _capturesManager.Ensure().Returns(Task.CompletedTask);
        _jobsManager.Rehydrate().Returns(Task.CompletedTask);
        _eventSequences.Rehydrate().Returns(Task.CompletedTask);
        _reducerObserver.Ensure().Returns(Task.CompletedTask);
        _reactorObserver.Ensure().Returns(Task.CompletedTask);
        _eventTypes.DiscoverAndRegister(_eventStore).Returns(Task.CompletedTask);
        _reactors.DiscoverAndRegister(EventStoreName.System, EventStoreNamespaceName.Default).Returns(Task.CompletedTask);
        _reactors.DiscoverAndRegister(_eventStore, _namespace).Returns(Task.CompletedTask);
        _projectionsServiceClient.Register(_eventStore, Arg.Any<IEnumerable<ProjectionDefinition>>()).Returns(Task.FromResult(Cratis.Monads.Result<ProjectionRegistrationError>.Success()));

        _grainFactory.GetGrain<INamespaces>(EventStoreName.System).Returns(_systemNamespaces);
        _grainFactory.GetGrain<INamespaces>(_eventStore).Returns(_namespaces);
        _grainFactory.GetGrain<IEventStoreSubscriptionsManager>(_eventStore).Returns(_eventStoreSubscriptionsManager);
        _grainFactory.GetGrain<IReadModelsManager>(_eventStore).Returns(_readModelsManager);
        _grainFactory.GetGrain<IProjectionsManager>(_eventStore).Returns(_projectionsManager);
        _grainFactory.GetGrain<IWebhooks>(_eventStore).Returns(_webhooksManager);
        _grainFactory.GetGrain<ICapturesManager>(_eventStore).Returns(_capturesManager);
        _grainFactory.GetGrain<IJobsManager>(0, new JobsManagerKey(_eventStore, _namespace)).Returns(_jobsManager);
        _grainFactory.GetGrain<IEventSequences>(0, new EventSequencesKey(_eventStore, _namespace)).Returns(_eventSequences);
        _grainFactory.GetGrain<IObserver>(_reducerObserverKey).Returns(_reducerObserver);
        _grainFactory.GetGrain<IObserver>(_reactorObserverKey).Returns(_reactorObserver);
        _namespaces.GetAll().Returns(Task.FromResult<IEnumerable<EventStoreNamespaceName>>([_namespace]));
    }

    protected static async Task FailThroughIncomingCallFilter(Exception exception)
    {
        var context = Substitute.For<IIncomingGrainCallContext>();
        context.Invoke().Returns(Task.FromException(exception));
        await new SerializableFailureIncomingCallFilter().Invoke(context);
    }

    /// <summary>
    /// Runs startup and then waits for the deferred background work it started, so a spec sees the whole outcome.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    protected Task Execute() => Execute(CancellationToken.None);

    protected async Task Execute(CancellationToken cancellationToken)
    {
        await ExecuteStartup(cancellationToken);
        await _startupTask.DeferredWork;
    }

    /// <summary>
    /// Runs only what readiness waits for.
    /// </summary>
    /// <param name="cancellationToken">The cancellation token for startup.</param>
    /// <returns>Awaitable task.</returns>
    protected Task ExecuteStartup(CancellationToken cancellationToken = default)
    {
        var execute = typeof(ChronicleServerStartupTask).GetMethod("Execute", BindingFlags.Instance | BindingFlags.NonPublic)!;
        return (Task)execute.Invoke(_startupTask, [cancellationToken])!;
    }

    protected static ProjectionDefinition CreateProjectionDefinition(ProjectionId identifier, ReadModelIdentifier readModel) => new(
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

    class TestAuthenticationService(Action onBootstrapClientsEnsured) : IAuthenticationService
    {
        public Task<Cratis.Chronicle.Storage.Security.User?> AuthenticateUser(
            Cratis.Chronicle.Concepts.Security.Username username,
            Cratis.Chronicle.Concepts.Security.Password password) => Task.FromResult<Cratis.Chronicle.Storage.Security.User?>(null);

        public Task EnsureDefaultAdminUser() => Task.CompletedTask;

        public Task EnsureBootstrapClients()
        {
            onBootstrapClientsEnsured();
            return Task.CompletedTask;
        }
#if DEVELOPMENT
        public Task EnsureDefaultClientCredentials() => Task.CompletedTask;
#endif
    }
}
