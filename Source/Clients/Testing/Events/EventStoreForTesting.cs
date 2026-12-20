// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

extern alias KernelConcepts;
extern alias KernelCore;
extern alias KernelGrpc;

using System.Collections.Concurrent;
using System.Text.Json;
using Cratis.Chronicle.Auditing;
using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Compliance.GDPR;
using Cratis.Chronicle.Confidentiality;
using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Events.Constraints;
using Cratis.Chronicle.Events.Migrations;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventSources;
using Cratis.Chronicle.EventStoreSubscriptions;
using Cratis.Chronicle.ExternalServices;
using Cratis.Chronicle.Identities;
using Cratis.Chronicle.Jobs;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Patterns;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.ProtectedValues;
using Cratis.Chronicle.Reactors;
using Cratis.Chronicle.Reactors.SideEffects;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Reducers;
using Cratis.Chronicle.Registrations;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Seeding;
using Cratis.Chronicle.Testing.EventSequences;
using Cratis.Chronicle.Testing.ReadModels;
using Cratis.Chronicle.Transactions;
using Cratis.Chronicle.Webhooks;
using Cratis.Json;
using Cratis.Serialization;
using Cratis.Traces;
using Cratis.Types;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using EventStoreSubscriptionsImpl = Cratis.Chronicle.EventStoreSubscriptions.EventStoreSubscriptions;
using ExternalServicesImpl = Cratis.Chronicle.ExternalServices.ExternalServices;
using FailedPartitionsImpl = Cratis.Chronicle.Observation.FailedPartitions;
using JobsImpl = Cratis.Chronicle.Jobs.Jobs;
using ObserversImpl = Cratis.Chronicle.Observation.Observers;
using ReactorsImpl = Cratis.Chronicle.Reactors.Reactors;
using WebhooksImpl = Cratis.Chronicle.Webhooks.Webhooks;

namespace Cratis.Chronicle.Testing.Events;

/// <summary>
/// Represents an implementation of <see cref="IEventStore"/> for testing.
/// </summary>
/// <remarks>
/// Provides a fully in-process event store backed by real client implementations wired to
/// in-process contract service implementations — no live Chronicle server required.
/// </remarks>
public class EventStoreForTesting : IEventStore, IDisposable
{
    /// <summary>
    /// The event store name used by constructors without an explicit identity.
    /// </summary>
    internal const string DefaultEventStoreName = "testing";

    /// <summary>
    /// The namespace used by constructors without an explicit identity.
    /// </summary>
    internal const string DefaultNamespaceName = "default";

    readonly ReadModelsForTesting _readModelsForTesting;
    readonly IReadModels _innerReadModels;
    readonly IEventLog? _scenarioEventLog;
    readonly INamingPolicy _namingPolicy;
    readonly JsonSerializerOptions _jsonSerializerOptions;
    readonly EventTypes _eventTypes;
    readonly EventSources.EventSources _eventSources;

    readonly Projections.Projections _projections;
    readonly Reducers.Reducers _reducers;
    readonly ICanProvideConstraints _constraintProvider;
    readonly TestingArtifactCatalog? _attributeConstraintCatalog;
    readonly ClientArtifactsActivator _artifactActivator;
    readonly ConcurrentDictionary<EventSequenceId, IEventSequence> _sequences = new();
    readonly Lazy<IConstraints> _constraints;
    readonly Lazy<IReactors> _reactors;
    readonly Lazy<IWebhooks> _webhooks;
    readonly Lazy<IExternalServices> _externalServices;
    readonly Lazy<IEventStoreSubscriptions> _subscriptions;
    readonly Lazy<IFailedPartitions> _failedPartitions;
    readonly Lazy<IObservers> _observers;
    readonly Lazy<IJobs> _jobs;
    readonly Lazy<IUnitOfWorkManager> _unitOfWorkManager;
    readonly Lazy<IEventSeeding> _seeding;
    readonly Lazy<IPatterns> _patterns;
    readonly Lazy<IPIIManager> _pii;
    readonly Lazy<IIdentityManager> _identities;
    readonly Lazy<Chronicle.Occurrences.Occurrences> _occurrences;

    /// <summary>
    /// Initializes a new instance of the <see cref="EventStoreForTesting"/> class.
    /// </summary>
    /// <param name="serviceProvider">Optional <see cref="IServiceProvider"/> for resolving reactor, reducer, and seeder instances.</param>
    public EventStoreForTesting(IServiceProvider? serviceProvider = null)
        : this(serviceProvider, DefaultClientArtifactsProvider.Default)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="EventStoreForTesting"/> class.
    /// </summary>
    /// <param name="serviceProvider">Optional <see cref="IServiceProvider"/> for resolving reactor, reducer, and seeder instances.</param>
    /// <param name="clientArtifactsProvider"><see cref="IClientArtifactsProvider"/> to use for artifact discovery.</param>
    public EventStoreForTesting(IServiceProvider? serviceProvider, IClientArtifactsProvider clientArtifactsProvider)
        : this(serviceProvider, clientArtifactsProvider, null)
    {
    }

    /// <summary>
    /// Initializes a test event store with optional Chronicle client settings.
    /// </summary>
    /// <param name="serviceProvider">Optional service provider for resolving artifacts, options, and logging.</param>
    /// <param name="clientArtifactsProvider">Artifacts to discover.</param>
    /// <param name="options">Optional Chronicle settings, including explicit artifacts and the unit-of-work lifecycle policy.</param>
    public EventStoreForTesting(IServiceProvider? serviceProvider, IClientArtifactsProvider clientArtifactsProvider, ChronicleOptions? options)
        : this(serviceProvider, clientArtifactsProvider, options, testingStore: null, eventLog: null)
    {
    }

    /// <summary>
    /// Initializes an isolated store with explicit occurrence time and optional capability advertisement.
    /// </summary>
    /// <param name="serviceProvider">Artifact services.</param>
    /// <param name="clientArtifactsProvider">Artifacts to discover.</param>
    /// <param name="options">Client options.</param>
    /// <param name="time">The occurrence clock.</param>
    /// <param name="capabilities">Optional capabilities; the default advertises Current.</param>
    public EventStoreForTesting(IServiceProvider? serviceProvider, IClientArtifactsProvider clientArtifactsProvider, ChronicleOptions? options, ScenarioTime time, KernelCapabilitiesForTesting? capabilities = null)
        : this(serviceProvider, clientArtifactsProvider, options, null, null, time, capabilities)
    {
    }

    /// <summary>
    /// Initializes an isolated store with an explicit identity, occurrence time, and optional capability advertisement.
    /// </summary>
    /// <param name="serviceProvider">Artifact services.</param>
    /// <param name="clientArtifactsProvider">Artifacts to discover.</param>
    /// <param name="options">Client options.</param>
    /// <param name="time">The occurrence clock.</param>
    /// <param name="eventStore">The event store name.</param>
    /// <param name="namespace">The event store namespace.</param>
    /// <param name="capabilities">Optional capabilities; the default advertises Current.</param>
    public EventStoreForTesting(IServiceProvider? serviceProvider, IClientArtifactsProvider clientArtifactsProvider, ChronicleOptions? options, ScenarioTime time, EventStoreName eventStore, EventStoreNamespaceName @namespace, KernelCapabilitiesForTesting? capabilities = null)
        : this(serviceProvider, clientArtifactsProvider, options, null, null, time, capabilities, eventStore, @namespace)
    {
    }

    /// <summary>
    /// Adopts an event scenario's already seeded storage and selected event log for read-model folding.
    /// </summary>
    /// <param name="serviceProvider">The artifact service provider.</param>
    /// <param name="clientArtifactsProvider">Artifacts to discover.</param>
    /// <param name="options">The scenario's client settings.</param>
    /// <param name="testingStore">The scenario's storage, or null to create a new store.</param>
    /// <param name="eventLog">The scenario's selected event log, or null to create one.</param>
    /// <param name="time">Optional occurrence clock.</param>
    /// <param name="capabilities">Optional kernel capabilities.</param>
    /// <param name="eventStore">Optional event store name; defaults to testing.</param>
    /// <param name="namespace">Optional namespace; defaults to default.</param>
#pragma warning disable CA2000 // Dispose objects before losing scope
    internal EventStoreForTesting(IServiceProvider? serviceProvider, IClientArtifactsProvider clientArtifactsProvider, ChronicleOptions? options, TestingEventStore? testingStore, IEventLog? eventLog, ScenarioTime? time = null, KernelCapabilitiesForTesting? capabilities = null, EventStoreName? eventStore = null, EventStoreNamespaceName? @namespace = null)
    {
        _scenarioEventLog = eventLog;
        ServiceProvider = serviceProvider ?? new DefaultServiceProvider();
        var configuredOptions = options;
        if (configuredOptions is null && ServiceProvider is not DefaultServiceProvider)
        {
            configuredOptions = ServiceProvider.GetService<IOptions<ChronicleOptions>>()?.Value;
        }

        ClientOptions = configuredOptions ?? new ChronicleOptions();
        _jsonSerializerOptions = Globals.JsonSerializerOptions ?? new JsonSerializerOptions();
        ExplicitSnapshot = ClientOptions.ExplicitArtifacts.CreateSnapshot();
        ClientArtifactsProvider = ExplicitSnapshot.ApplyTo(clientArtifactsProvider);
        _namingPolicy = new CamelCaseNamingPolicy();
        var loggerFactory = new NullLoggerFactory();
        _artifactActivator = new ClientArtifactsActivator(ServiceProvider, loggerFactory);
        var ambientArtifacts = ReferenceEquals(ClientArtifactsProvider, clientArtifactsProvider)
            && clientArtifactsProvider is not (StoreClientArtifactsProvider or ExplicitArtifactCatalog);
        var shareGenerator = ShareSchemaGenerator && CanShareSchemas(ambientArtifacts);

        // Use the same discovery snapshot for both cache lookups and for shared generator creation.
        var universe = TypeUniverse.Current;
        var generator = shareGenerator
            ? SchemaGeneratorsForTesting.GetOrCreate(universe, _namingPolicy, ClientArtifactsProvider, () => CreateJsonSchemaGenerator(universe))
            : CreateJsonSchemaGenerator();
        JsonSchemaGenerator = new IsolatedJsonSchemaGenerator(generator);

        // Discovery needs a connection first; the root resolves the registry only after discovery.
        TestingStore = testingStore ?? new TestingEventStore(eventStore ?? new EventStoreName(DefaultEventStoreName), @namespace ?? new EventStoreNamespaceName(DefaultNamespaceName), () => _eventTypes!, time, capabilities);
        Connection = TestingStore.Connection;

        // Store-scoped recipes never enter the process-wide catalog. Service-dependent entries fall back separately.
        Metadata = ShareApplicationMetadata && ShareSchemaGenerator && ambientArtifacts
            ? TestingArtifactCatalogs.GetOrCreate(universe, _namingPolicy, TestingStore.Name.Value, ClientArtifactsProvider)
            : null;
        SeedCatalog = shareGenerator ? Metadata : null;

        var eventTypeMigrators = new EventTypeMigrators(ClientArtifactsProvider, ServiceProvider);
        _eventTypes = new EventTypes(this, JsonSchemaGenerator, ClientArtifactsProvider, eventTypeMigrators, enableEventTypeGenerationValidation: false, namingPolicy: _namingPolicy);
        _eventTypes.UseMigrationServices(ServiceProvider);
        if (!shareGenerator || Metadata is null)
        {
            _eventTypes.Discover().GetAwaiter().GetResult();
        }
        else
        {
            Metadata.DiscoverEventTypes(_eventTypes);
        }

        EventTypeMigrators = _eventTypes.PreparedMigrators;

        // The in-memory event log validates appends against the same definitions a real Kernel would hold.
        _eventSources = new EventSources.EventSources(this, ClientArtifactsProvider);
        DiscoverEventSources(_eventSources);

        EventSerializer = new EventSerializer(ClientArtifactsProvider, _artifactActivator, _eventTypes, _jsonSerializerOptions);

        var reducerObservers = new ReducerObservers();

        _projections = new Projections.Projections(
            this,
            _eventTypes,
            ClientArtifactsProvider,
            _namingPolicy,
            _artifactActivator,
            _jsonSerializerOptions,
            NullLogger<Projections.Projections>.Instance)
        {
            Graphs = new(ClientArtifactsProvider, _artifactActivator, _namingPolicy, _eventTypes, JsonSchemaGenerator, Chronicle.Sinks.WellKnownSinkTypes.InMemoryGraph)
        };
        if (Metadata is { } catalog)
        {
            _projections.ModelBoundSource = catalog.ModelBoundSource;
            _projections.FluentArtifacts = catalog.GetFluentProjections(ClientArtifactsProvider);
        }

        ExplicitSnapshot.ApplyTo(_projections);
        _projections.Discover().GetAwaiter().GetResult();

        _reducers = new Reducers.Reducers(
            this,
            ClientArtifactsProvider,
            ServiceProvider,
            _artifactActivator,
            new ReducerValidator(),
            _eventTypes,
            _namingPolicy,
            _jsonSerializerOptions,
            new BaseIdentityProvider(),
            reducerObservers,
            new ActivitySource<Reducers.Reducers>(),
            NullLogger<Reducers.Reducers>.Instance)
        {
            DiscoverDescriptors = Metadata is { } shared ? shared.GetReducerDescriptors : null
        };
        _reducers.Discover().GetAwaiter().GetResult();

        var readModelWatcherManager = new ReadModelWatcherManager(new ReadModelWatcherFactory(this, _jsonSerializerOptions));

        var materializedReadModels = new MaterializedReadModels(
            this,
            _projections,
            _reducers,
            JsonSchemaGenerator,
            (Connection as IChronicleServicesAccessor)!,
            _jsonSerializerOptions,
            NullLogger<MaterializedReadModels>.Instance);

        var realReadModels = new Chronicle.ReadModels.ReadModels(
            this,
            _namingPolicy,
            _projections,
            _reducers,
            _eventTypes,
            JsonSchemaGenerator,
            Options.Create(new ChronicleOptions()),
            _jsonSerializerOptions,
            readModelWatcherManager,
            reducerObservers,
            materializedReadModels,
            NullLogger<Chronicle.ReadModels.ReadModels>.Instance);

        _attributeConstraintCatalog = shareGenerator ? Metadata : null;
        _constraintProvider = CreateConstraintProvider();
        _innerReadModels = realReadModels;
        _readModelsForTesting = CreateReadModelsForStorage(realReadModels, testingStore);
        ReadModels = _readModelsForTesting;
        DecisionReads.RegisterTesting(this, new DecisionReadsForTesting(
            this,
            new DecisionReads(this, _projections, JsonSchemaGenerator, _jsonSerializerOptions),
            _readModelsForTesting));

        _constraints = new Lazy<IConstraints>(() => new Constraints(this, [_constraintProvider]));
        _reactors = new Lazy<IReactors>(CreateReactors);
        _webhooks = new Lazy<IWebhooks>(() => new WebhooksImpl(_eventTypes, this, NullLogger<WebhooksImpl>.Instance));
        _externalServices = new Lazy<IExternalServices>(() => new ExternalServicesImpl(this, NullLogger<ExternalServicesImpl>.Instance));
        _subscriptions = new Lazy<IEventStoreSubscriptions>(() => new EventStoreSubscriptionsImpl(
            _eventTypes,
            this,
            NullLogger<EventStoreSubscriptionsImpl>.Instance));
        _failedPartitions = new Lazy<IFailedPartitions>(() => new FailedPartitionsImpl(this));
        _observers = new Lazy<IObservers>(() => new ObserversImpl(this));
        _jobs = new Lazy<IJobs>(() => new JobsImpl(this));

        // Production EventStore reads ChronicleOptions (also configured by the ASP.NET Core host).
        // Worker hosts configure ChronicleClientOptions instead. IOptions<T> can resolve an
        // unconfigured default, so falling back must consider the policy, not just nullability.
        // DefaultServiceProvider cannot resolve unregistered interfaces.
        var lifecyclePolicy = configuredOptions?.UnitOfWorkLifecyclePolicy ?? UnitOfWorkLifecyclePolicy.Compatibility;
        if (options is null && lifecyclePolicy == UnitOfWorkLifecyclePolicy.Compatibility && ServiceProvider is not DefaultServiceProvider)
        {
            lifecyclePolicy = ServiceProvider.GetService<IOptions<ChronicleClientOptions>>()?.Value.UnitOfWorkLifecyclePolicy ?? lifecyclePolicy;
        }
        var logger = ServiceProvider is DefaultServiceProvider ? null : ServiceProvider.GetService<ILogger<UnitOfWork>>();
        _unitOfWorkManager = new Lazy<IUnitOfWorkManager>(() => new UnitOfWorkManager(this, null, lifecyclePolicy, logger));
        _patterns = new Lazy<IPatterns>(() => new Patterns.Patterns(this));
        _seeding = new Lazy<IEventSeeding>(() => new EventSeeding(
            Name,
            Connection,
            _eventTypes,
            EventSerializer,
            ClientArtifactsProvider,
            ServiceProvider,
            _artifactActivator,
            NullLogger<EventSeeding>.Instance,
            EventSources));
        _pii = new Lazy<IPIIManager>(() => new PIIManager(Name, Namespace, Connection));
        _identities = new Lazy<IIdentityManager>(() => new IdentityManager(Name, Namespace, Connection));
        _occurrences = new(CreateOccurrences);
    }
#pragma warning restore CA2000 // Dispose objects before losing scope

    /// <summary>
    /// Gets or sets whether newly constructed stores with equivalent, service-independent schema providers share a schema generator. Defaults to true.
    /// Each store receives isolated copies of generated schemas regardless of this setting.
    /// </summary>
    /// <remarks>
    /// Schema providers that may depend on store-specific services receive fresh schema generators.
    /// Changing this setting does not affect existing stores.
    /// </remarks>
    public static bool ShareSchemaGenerator { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether newly constructed stores over equivalent artifact catalogs reuse the
    /// discovered application metadata instead of discovering it again. Each store receives its own copies of every mutable object
    /// regardless of this setting.
    /// </summary>
    /// <remarks>
    /// Service-dependent discovery, store-scoped artifact catalogs and <see cref="ShareSchemaGenerator"/> set to
    /// <see langword="false"/> disable sharing for the affected artifacts. Changing this setting does not affect existing stores.
    /// </remarks>
    public static bool ShareApplicationMetadata { get; set; } = true;

    /// <inheritdoc/>
    public EventStoreName Name => TestingStore.Name;

    /// <inheritdoc/>
    public EventStoreNamespaceName Namespace => TestingStore.Namespace;

    /// <inheritdoc/>
    public IChronicleConnection Connection { get; }

    /// <summary>
    /// Gets the explicitly driven occurrence clock.
    /// </summary>
    public ScenarioTime Time => TestingStore.Time;

    /// <summary>
    /// Gets the kernel capability switch. Schemas are selected during construction; later switches affect operations only.
    /// </summary>
    public KernelCapabilitiesForTesting Capabilities => TestingStore.Capabilities;

    /// <summary>
    /// Gets the commit-then-drop-reply driver.
    /// </summary>
    public DropReplyInterceptor Replies => TestingStore.Replies;

    /// <inheritdoc/>
    public Chronicle.Occurrences.IOccurrences Occurrences => _occurrences.Value;

    /// <inheritdoc/>
    public IEventTypes EventTypes => _eventTypes;

    /// <inheritdoc/>
    public IEventSources EventSources => _eventSources;

    /// <inheritdoc/>
    public IUnitOfWorkManager UnitOfWorkManager => _unitOfWorkManager.Value;

    /// <inheritdoc/>
    public IConstraints Constraints => _constraints.Value;

    /// <inheritdoc/>
    public IEventLog EventLog => _scenarioEventLog ?? (IEventLog)GetEventSequence(EventSequenceId.Log);

    /// <inheritdoc/>
    public IReactors Reactors => _reactors.Value;

    /// <inheritdoc/>
    public IReducers Reducers => _reducers;

    /// <inheritdoc/>
    public IProjections Projections => _projections;

    /// <inheritdoc/>
    public IWebhooks Webhooks => _webhooks.Value;

    /// <inheritdoc/>
    public IExternalServices ExternalServices => _externalServices.Value;

    /// <inheritdoc/>
    public IEventStoreSubscriptions Subscriptions => _subscriptions.Value;

    /// <inheritdoc/>
    public IFailedPartitions FailedPartitions => _failedPartitions.Value;

    /// <inheritdoc/>
    public IObservers Observers => _observers.Value;

    /// <inheritdoc/>
    public IJobs Jobs => _jobs.Value;

    /// <inheritdoc/>
    public IReadModels ReadModels { get; }

    /// <inheritdoc/>
    public IReadModelReactors ReadModelReactors { get; } = new NullReadModelReactors();

    /// <inheritdoc/>
    public IEventSeeding Seeding => _seeding.Value;

    /// <inheritdoc/>
    /// <remarks>
    /// Backed by the real client implementation, so a scenario that asks what a scope usually does gets the answer
    /// the in-process services hold rather than an exception from a surface it is exercising.
    /// </remarks>
    public IPatterns Patterns => _patterns.Value;

    /// <inheritdoc/>
    public IPIIManager PII => _pii.Value;

    /// <inheritdoc/>
    public IIdentityManager Identities => _identities.Value;

    /// <inheritdoc/>
    public RegistrationOutcome Registration { get; private set; } = RegistrationOutcome.NotRun;

    /// <summary>
    /// Gets the settings used to configure this test store.
    /// </summary>
    internal ChronicleOptions ClientOptions { get; }

    /// <summary>
    /// Gets the application metadata shared with equivalent stores, or <see langword="null"/> when this store discovers its own.
    /// </summary>
    internal TestingArtifactCatalog? Metadata { get; }

    /// <summary>
    /// Gets the catalog only when schema and migration seed discovery can be shared.
    /// </summary>
    internal TestingArtifactCatalog? SeedCatalog { get; }

    /// <summary>
    /// Gets the original immutable recipes for this scenario store.
    /// </summary>
    internal ExplicitArtifactsSnapshot ExplicitSnapshot { get; }

    /// <summary>
    /// Gets the <see cref="IJsonSchemaGenerator"/> used by this event store.
    /// </summary>
    internal IJsonSchemaGenerator JsonSchemaGenerator { get; }

    /// <summary>
    /// Gets the <see cref="IClientArtifactsProvider"/> used by this event store.
    /// </summary>
    internal IClientArtifactsProvider ClientArtifactsProvider { get; }

    /// <summary>
    /// Gets the <see cref="IEventSerializer"/> used by this event store.
    /// </summary>
    internal IEventSerializer EventSerializer { get; }

    /// <summary>
    /// Gets the migrators activated with this store's service provider.
    /// </summary>
    internal IEventTypeMigrators EventTypeMigrators { get; }

    /// <summary>
    /// Gets the single storage root used by append and read-model processing.
    /// </summary>
    internal TestingEventStore TestingStore { get; }

    /// <summary>
    /// Gets the provider used to activate the store's artifacts.
    /// </summary>
    internal IServiceProvider ServiceProvider { get; }

    /// <summary>
    /// Creates a <see cref="ReadModelScenario{TReadModel}"/> that folds through this store's artifacts instead of building a store of its own.
    /// </summary>
    /// <typeparam name="TReadModel">The type of read model to fold.</typeparam>
    /// <param name="serviceProvider">Optional <see cref="IServiceProvider"/> for activating the reducer or projection; defaults to this store's.</param>
    /// <returns>A scenario that owns its input, seeds, instances and <see cref="ReadModelScenario{TReadModel}.ReadModels"/> surface.</returns>
    /// <remarks>
    /// <para>
    /// This is for test infrastructure that folds many read models against one store, such as a command
    /// scenario materializing each read model its command reads. Constructing a <see cref="ReadModelScenario{TReadModel}"/>
    /// builds a whole in-memory store for every fold; this scenario borrows the discovered artifacts, event types,
    /// serialization and event type schemas of this store instead. Specs that test one read model should keep
    /// constructing <see cref="ReadModelScenario{TReadModel}"/> directly.
    /// </para>
    /// <para>
    /// The scenario behaves like one constructed with this store's artifacts: its input is folded on its own and never
    /// read from this store's event log, its seeds and results stay in the scenario, and
    /// <see cref="ReadModelScenario{TReadModel}.WithProjection"/> applies to the scenario alone. Disposing it releases
    /// only what the scenario created; this store and its service provider remain usable. Serialization and compliance
    /// always come from this store, so a <paramref name="serviceProvider"/> or registered
    /// <see cref="ReadModelScenario{TReadModel}.Services"/> changes how the handler is activated, not how events are
    /// serialized.
    /// </para>
    /// </remarks>
    public ReadModelScenario<TReadModel> CreateReadModelScenario<TReadModel>(IServiceProvider? serviceProvider = null)
        where TReadModel : class =>
        ReadModelScenario<TReadModel>.Borrowing(this, serviceProvider);

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_occurrences.IsValueCreated) _occurrences.Value.Dispose();
        TestingStore.Dispose();
        GC.SuppressFinalize(this);
    }

    /// <inheritdoc/>
    public Task DiscoverAll() => Task.CompletedTask;

    /// <inheritdoc/>
    /// <remarks>
    /// There is no kernel to register with - the artifacts are already wired to in-process services - so this only
    /// publishes the outcome discovery arrived at, keeping the same <see cref="RegistrationOutcome.NotRun"/>-until-run
    /// transition a live event store has.
    /// </remarks>
    public Task RegisterAll()
    {
        Registration = new RegistrationOutcome(true, _projections.ArtifactRegistrations);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public IEventSequence GetEventSequence(EventSequenceId id) =>
        _sequences.GetOrAdd(id, CreateEventSequence);

    /// <inheritdoc/>
    public Task<IEnumerable<EventStoreNamespaceName>> GetNamespaces(CancellationToken cancellationToken = default)
    {
        ReadProtectionGuard.Read(nameof(GetNamespaces));
        return Task.FromResult(Enumerable.Empty<EventStoreNamespaceName>());
    }

    /// <summary>
    /// Registers a pre-seeded read model instance so that production code calling
    /// <see cref="IReadModels.GetInstanceById{TReadModel}(ReadModelKey, ReadModelSessionId?)"/> can retrieve it during the test.
    /// </summary>
    /// <typeparam name="TReadModel">The type of read model to register.</typeparam>
    /// <param name="eventSourceId">The event source identifier to associate with the read model instance.</param>
    /// <param name="instance">The read model instance to pre-seed.</param>
    internal void RegisterReadModelInstance<TReadModel>(EventSourceId eventSourceId, TReadModel instance)
        where TReadModel : class =>
        _readModelsForTesting.RegisterInstance(eventSourceId, instance);

    /// <summary>
    /// Populates the event-source registry from this store's artifacts.
    /// </summary>
    /// <param name="sources">The registry to populate.</param>
    internal void DiscoverEventSources(EventSources.EventSources sources)
    {
        if (Metadata is { } catalog)
        {
            catalog.DiscoverEventSources(sources);
        }
        else
        {
            sources.Discover().GetAwaiter().GetResult();
        }
    }

    /// <summary>
    /// Creates a constraint provider whose fluent builders run against this store and its services.
    /// </summary>
    /// <returns>The constraint provider.</returns>
    internal ICanProvideConstraints CreateConstraintProvider() =>
        TestingEventStore.DiscoverConstraints(ClientArtifactsProvider, _eventTypes, _artifactActivator, _attributeConstraintCatalog);

    /// <summary>
    /// Creates a read model surface for one borrowing scenario, sharing nothing mutable with this store's own surface.
    /// </summary>
    /// <returns>A surface that refuses observation and does not read this store's event log.</returns>
    internal ReadModelsForTesting CreateScopedReadModels()
    {
        var readModels = new ReadModelsForTesting(_innerReadModels, EventLog, this) { IgnoresStoreLog = true };
        readModels.DisableObservation();
        return readModels;
    }

    Chronicle.Occurrences.Occurrences CreateOccurrences()
    {
        var occurrences = new Chronicle.Occurrences.Occurrences(this);
        occurrences.Configure(ClientArtifactsProvider, JsonSchemaGenerator, _jsonSerializerOptions, ServiceProvider, _artifactActivator, new CausationManager(), new BaseIdentityProvider(), NullLogger<Chronicle.Occurrences.Occurrences>.Instance, ClientOptions);
        occurrences.InitializeForTesting();
        return occurrences;
    }

    ReadModelsForTesting CreateReadModelsForStorage(IReadModels inner, TestingEventStore? scenarioStorage)
    {
        if (scenarioStorage is null)
        {
            TestingStore.Seed(_constraintProvider, JsonSchemaGenerator, EventTypeMigrators, _eventSources.All, SeedCatalog).GetAwaiter().GetResult();
        }

        return new ReadModelsForTesting(inner, EventLog, this, foldReads: _scenarioEventLog is not null);
    }

    IEventSequence CreateEventSequence(EventSequenceId id)
    {
        var constraints = new InProcessConstraints(_constraintProvider);
        constraints.Discover().GetAwaiter().GetResult();
        return TestingStore.CreateSequence(id, EventSerializer, constraints, _eventSources);
    }

    bool CanShareSchemas(bool ambientArtifacts)
    {
        var providers = ClientArtifactsProvider.ComplianceForTypesProviders
            .Concat(ClientArtifactsProvider.ComplianceForPropertiesProviders)
            .Concat(ClientArtifactsProvider.SecurityForTypesProviders)
            .Concat(ClientArtifactsProvider.SecurityForPropertiesProviders)
            .ToArray();

        // Only the built-in, stateless implementations are known not to capture store-local state.
        // A parameterless application provider can still read ambient configuration when activated.
        return providers.All(type => type == typeof(PIIMetadataProvider) || type == typeof(EncryptedMetadataProvider)) &&
            (ServiceProvider.GetType() == typeof(DefaultServiceProvider) ||
             (ambientArtifacts && ArtifactSharing.IsIndependent(ServiceProvider, providers)));
    }

    JsonSchemaGenerator CreateJsonSchemaGenerator(ITypes? universe = null) => new(
        new ComplianceMetadataResolver(
            new KnownInstancesOf<ICanProvideComplianceMetadataForType>(Activate<ICanProvideComplianceMetadataForType>(ClientArtifactsProvider.ComplianceForTypesProviders)),
            new KnownInstancesOf<ICanProvideComplianceMetadataForProperty>(Activate<ICanProvideComplianceMetadataForProperty>(ClientArtifactsProvider.ComplianceForPropertiesProviders))),
        new SecurityMetadataResolver(
            new KnownInstancesOf<ICanProvideSecurityMetadataForType>(Activate<ICanProvideSecurityMetadataForType>(ClientArtifactsProvider.SecurityForTypesProviders)),
            new KnownInstancesOf<ICanProvideSecurityMetadataForProperty>(Activate<ICanProvideSecurityMetadataForProperty>(ClientArtifactsProvider.SecurityForPropertiesProviders))),
        _namingPolicy,
        universe is null ? null : DerivedTypes.For(universe));

    T[] Activate<T>(IEnumerable<Type> artifactTypes)
        where T : class =>
        artifactTypes.Select(type =>
        {
            var activated = _artifactActivator.ActivateNonDisposable<T>(type);
            if (activated.TryGetException(out var error))
            {
                throw new ClientArtifactActivationFailed(type, error);
            }
            return activated.GetResult();
        }).ToArray();

    ReactorsImpl CreateReactors()
    {
        var reactors = new ReactorsImpl(
            this,
            _eventTypes,
            ClientArtifactsProvider,
            ServiceProvider,
            _artifactActivator,
            new ReactorMiddlewaresActivator(ClientArtifactsProvider, _artifactActivator, NullLogger<ReactorMiddlewaresActivator>.Instance),
            EventSerializer,
            new CausationManager(),
            new BaseIdentityProvider(),
            new ActivitySource<ReactorsImpl>(),
            new ReactorSideEffectHandlers(new KnownInstancesOf<IReactorSideEffectHandler>(
            [
                new EventResultHandler(),
                new EventsResultHandler(),
                new EventForEventSourceIdResultHandler(),
                new EventsForEventSourceIdResultHandler(),
                new MixedSideEffectsResultHandler(),
                new EventsWithConcurrencyScopesResultHandler(),
                new EventsWithDecisionReadsResultHandler()
            ])),
            new ReactorContextValuesBuilder(new KnownInstancesOf<IReactorContextValuesProvider>(
            [
                new EventSourceIdValuesProvider(),
                new EventStreamIdValuesProvider(),
                new EventStreamTypeValuesProvider(),
                new EventSourceTypeValuesProvider(),
                new SubjectValuesProvider()
            ])),
            new ReactorMethodArgumentsResolver(),
            NullLogger<ReactorsImpl>.Instance,
            Microsoft.Extensions.Logging.Abstractions.NullLoggerFactory.Instance);
        ExplicitSnapshot.ApplyTo(reactors);
        if (ExplicitSnapshot.Reactors.Length > 0 || ExplicitSnapshot.Types.Any(_ => _.Kind == ExplicitArtifactKind.Reactor))
        {
            reactors.Discover().GetAwaiter().GetResult();
        }
        return reactors;
    }
}
