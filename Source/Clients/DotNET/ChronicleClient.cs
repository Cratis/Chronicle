// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Reactive.Linq;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using System.Text.Json.Serialization;
using Cratis.Chronicle.Auditing;
using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Confidentiality;
using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.Queries;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Events.Migrations;
using Cratis.Chronicle.EventSequences.Concurrency;
using Cratis.Chronicle.Identities;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Reactors;
using Cratis.Chronicle.Reactors.SideEffects;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Seeding;
using Cratis.Chronicle.Serverless;
using Cratis.Json;
using Cratis.Serialization;
using Grpc.Core;
using Microsoft.Extensions.Logging;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle;

/// <summary>
/// Represents an implementation of <see cref="IChronicleClient"/>.
/// </summary>
public class ChronicleClient : IChronicleClient, IDisposable
{
    const string DefaultSoftwareVersion = "1.0.0";
    const string VersionMetadataKey = "softwareVersion";
    const string CommitMetadataKey = "softwareCommit";
    const string DotNetClientVersionMetadataKey = ".NET Client Version";
    const string DotNetClientCommitMetadataKey = ".NET Client Commit";
    const string ProgramIdentifierMetadataKey = "programIdentifier";
    const string OperatingSystemMetadataKey = "os";
    const string MachineNameMetadataKey = "machineName";
    const string ProcessMetadataKey = "process";

    readonly Lock _deploymentCheckLock = new();
    readonly ConcurrentDictionary<EventStoreName, Lazy<Task>> _deploymentChecks = new();

    readonly IChronicleConnection _connection;
    readonly IChronicleServicesAccessor _servicesAccessor;
    readonly IJsonSchemaGenerator _jsonSchemaGenerator;
    readonly IConcurrencyScopeStrategies _concurrencyScopeStrategies;
    readonly IClientArtifactsActivator _artifactActivator;
    readonly IClientArtifactsProvider _artifactsProvider;
    readonly IServiceProvider _serviceProvider;
    readonly IIdentityProvider _identityProvider;
    readonly ICorrelationIdAccessor _correlationIdAccessor;
    readonly IEventStoreNamespaceResolver _namespaceResolver;
    readonly ILoggerFactory _loggerFactory;
    readonly IEventTypeMigrators _eventTypeMigrators;
    readonly INamingPolicy _namingPolicy;
#pragma warning disable CA2213 // Never disposed: the stores, registries, connection and channel keep observing its token after Dispose; cancelling it is the release.
    readonly CancellationTokenSource _lifetime = new();
#pragma warning restore CA2213
    readonly ReactorDeliveryShutdown _reactorDeliveryShutdown = new();
    readonly GlobalSeedRegistration _globalSeedRegistration = new();

    /// <summary>
    /// The event stores handed out, keyed on their name, resolved namespace, and registration mode.
    /// </summary>
    /// <remarks>
    /// Lazy&lt;Task&lt;T&gt;&gt; with ExecutionAndPublication so that concurrent callers asking for the same event
    /// store share one construction rather than each building their own. Constructing one discovers every client
    /// artifact and connects, so the plain check-then-add this replaced let two callers do all of that twice and
    /// then handed the loser a store that was no longer the cached one.
    /// </remarks>
    readonly ConcurrentDictionary<EventStoreKey, EventStoreEntry> _eventStores = new();
    readonly ConcurrentDictionary<(string EventStore, string Namespace), Branches.BranchName> _branchNames = new();
    readonly TimeProvider _startupTimeProvider = TimeProvider.System;
    CancellationTokenSource? _deploymentCheckCancellation;
    int _isDisposed;
    int _serverlessReported;
    global::Cratis.Chronicle.Federation.IFederationEnrollments? _federation;
    global::Cratis.Chronicle.Federation.IFederationPolicies? _federationPolicies;

    /// <summary>
    /// Initializes a new instance of the <see cref="ChronicleClient"/> class.
    /// </summary>
    /// <remarks>
    /// This initializes the client with the development connection string
    /// (<see cref="ChronicleConnectionString.Development" />), which includes the default development
    /// client credentials.
    /// </remarks>
    public ChronicleClient()
        : this(ChronicleConnectionString.Development)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ChronicleClient"/> class.
    /// </summary>
    /// <param name="connectionString">Connection string to use.</param>
    public ChronicleClient(string connectionString)
        : this(new ChronicleConnectionString(connectionString))
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ChronicleClient"/> class.
    /// </summary>
    /// <param name="connectionString"><see cref="ChronicleConnectionString"/> to connect with.</param>
    public ChronicleClient(ChronicleConnectionString connectionString)
        : this(ChronicleOptions.FromConnectionString(connectionString))
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ChronicleClient"/> class.
    /// </summary>
    /// <param name="options"><see cref="ChronicleOptions"/> to use.</param>
    /// <param name="artifactsProvider">Optional <see cref="IClientArtifactsProvider"/>. Defaults to <see cref="DefaultClientArtifactsProvider.Default"/> if not provided.</param>
    /// <param name="serviceProvider">Optional <see cref="IServiceProvider"/>. Defaults to <see cref="DefaultServiceProvider"/> if not provided.</param>
    /// <param name="identityProvider">Optional <see cref="IIdentityProvider"/>. Defaults to <see cref="BaseIdentityProvider"/> if not provided.</param>
    /// <param name="correlationIdAccessor">Optional <see cref="ICorrelationIdAccessor"/>. Defaults to <see cref="CorrelationIdAccessor"/> if not provided.</param>
    /// <param name="namespaceResolver">Optional <see cref="IEventStoreNamespaceResolver"/>. Defaults to <see cref="DefaultEventStoreNamespaceResolver"/> if not provided.</param>
    /// <param name="loggerFactory">Optional <see cref="ILoggerFactory"/>. Defaults to a no-op factory if not provided.</param>
    /// <param name="namingPolicy">Optional <see cref="INamingPolicy"/>. Defaults to <see cref="DefaultNamingPolicy"/> if not provided.</param>
    /// <exception cref="InvalidServerlessConfiguration">Thrown when serverless mode is on and the configuration is not valid.</exception>
    public ChronicleClient(
        ChronicleOptions options,
        IClientArtifactsProvider? artifactsProvider = null,
        IServiceProvider? serviceProvider = null,
        IIdentityProvider? identityProvider = null,
        ICorrelationIdAccessor? correlationIdAccessor = null,
        IEventStoreNamespaceResolver? namespaceResolver = null,
        ILoggerFactory? loggerFactory = null,
        INamingPolicy? namingPolicy = null)
    {
        Options = options;
        _artifactsProvider = artifactsProvider ?? DefaultClientArtifactsProvider.Default;
        _serviceProvider = serviceProvider ?? new DefaultServiceProvider();
        _identityProvider = identityProvider ?? new BaseIdentityProvider();
        _correlationIdAccessor = correlationIdAccessor ?? new CorrelationIdAccessor();
        _namespaceResolver = namespaceResolver ?? new DefaultEventStoreNamespaceResolver();
        _loggerFactory = loggerFactory ?? new LoggerFactory();
        _namingPolicy = namingPolicy ?? new DefaultNamingPolicy();

        var result = InitializeInternal();
        CausationManager = result.CausationManager;
        _jsonSchemaGenerator = result.JsonSchemaGenerator;
        _concurrencyScopeStrategies = result.ConcurrencyScopeStrategies;
        _artifactActivator = result.ArtifactActivator;
        _eventTypeMigrators = new EventTypeMigrators(_artifactsProvider, _serviceProvider);

        var connectionLifecycle = new ConnectionLifecycle(_loggerFactory.CreateLogger<ConnectionLifecycle>());

        var certificatePath = options.Tls.CertificatePath ?? options.ConnectionString.CertificatePath;
        var certificatePassword = options.Tls.CertificatePassword ?? options.ConnectionString.CertificatePassword;

        // The Chronicle server always serves its port over TLS, generating a self-signed certificate
        // on every start when none is configured. That certificate is never persisted or trusted, so
        // the client skips validation by default and a development server and client connect without
        // any certificate setup. Opt into full validation with skipTlsValidation=false (or
        // Tls.SkipCertificateValidation = false) against a server whose certificate is verifiable.
        var skipTlsValidation = TlsCertificateValidationPolicy.ShouldSkip(options.Tls, options.ConnectionString);
        var skipCompatibilityCheck = CompatibilityCheckPolicy.ShouldSkip(options, options.ConnectionString);

        // Loaded once here and shared by every TLS connection the client makes to the Chronicle server.
        var caCertificatePath = options.Tls.CaCertificatePath ?? options.ConnectionString.CaCertificatePath;
        var certificateAuthorities = string.IsNullOrEmpty(caCertificatePath) ? null : CertificateLoader.LoadCertificateAuthorities(caCertificatePath);

        var tokenProvider = CreateTokenProvider(options, skipTlsValidation, certificateAuthorities);

        _connection = new ChronicleConnection(
            options.ConnectionString,
            options.ConnectTimeout,
            options.MaxReceiveMessageSize,
            options.MaxSendMessageSize,
            connectionLifecycle,
            new Tasks.TaskFactory(),
            _correlationIdAccessor,
            _loggerFactory,
            _lifetime.Token,
            _loggerFactory.CreateLogger<ChronicleConnection>(),
            skipTlsValidation,
            certificatePath,
            certificatePassword,
            tokenProvider,
            skipCompatibilityCheck: skipCompatibilityCheck,
            skipKeepAlive: options.SkipKeepAlive,
            serverAddressResolver: null,
            loadBalancerStrategy: options.LoadBalancerStrategy,
            timeProvider: null,
            certificateAuthorities: certificateAuthorities,
            sessionResetOptions: options.SessionReset,
            maximumRefusalGap: 2 * ObservationReconnectBackoff.DefaultMaxDelay)
        {
            MultiplexObservation = options.MultiplexObservation,
            DefaultCallDeadline = options.DefaultCallDeadline,
            ClientStopping = _reactorDeliveryShutdown.Stopping
        };
        _servicesAccessor = (_connection as IChronicleServicesAccessor)!;
        _connection.Lifecycle.OnDisconnected += _globalSeedRegistration.Reset;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ChronicleClient"/> class.
    /// </summary>
    /// <param name="connection"><see cref="IChronicleConnection"/> to use.</param>
    /// <param name="options">Optional <see cref="ChronicleOptions"/>.</param>
    /// <param name="artifactsProvider">Optional <see cref="IClientArtifactsProvider"/>. Defaults to <see cref="DefaultClientArtifactsProvider.Default"/> if not provided.</param>
    /// <param name="serviceProvider">Optional <see cref="IServiceProvider"/>. Defaults to <see cref="DefaultServiceProvider"/> if not provided.</param>
    /// <param name="identityProvider">Optional <see cref="IIdentityProvider"/>. Defaults to <see cref="BaseIdentityProvider"/> if not provided.</param>
    /// <param name="correlationIdAccessor">Optional <see cref="ICorrelationIdAccessor"/>. Defaults to <see cref="CorrelationIdAccessor"/> if not provided.</param>
    /// <param name="namespaceResolver">Optional <see cref="IEventStoreNamespaceResolver"/>. Defaults to <see cref="DefaultEventStoreNamespaceResolver"/> if not provided.</param>
    /// <param name="loggerFactory">Optional <see cref="ILoggerFactory"/>. Defaults to a no-op factory if not provided.</param>
    /// <param name="namingPolicy">Optional <see cref="INamingPolicy"/>. Defaults to <see cref="DefaultNamingPolicy"/> if not provided.</param>
    /// <exception cref="InvalidServerlessConfiguration">Thrown when serverless mode is on and the configuration is not valid.</exception>
    public ChronicleClient(
        IChronicleConnection connection,
        ChronicleOptions options,
        IClientArtifactsProvider? artifactsProvider = null,
        IServiceProvider? serviceProvider = null,
        IIdentityProvider? identityProvider = null,
        ICorrelationIdAccessor? correlationIdAccessor = null,
        IEventStoreNamespaceResolver? namespaceResolver = null,
        ILoggerFactory? loggerFactory = null,
        INamingPolicy? namingPolicy = null)
        : this(TimeProvider.System, connection, options, artifactsProvider, serviceProvider, identityProvider, correlationIdAccessor, namespaceResolver, loggerFactory, namingPolicy)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ChronicleClient"/> class.
    /// </summary>
    /// <param name="startupTimeProvider">Clock used to read and write projection observations.</param>
    /// <param name="connection"><see cref="IChronicleConnection"/> to use.</param>
    /// <param name="options">Optional <see cref="ChronicleOptions"/>.</param>
    /// <param name="artifactsProvider">Optional <see cref="IClientArtifactsProvider"/>. Defaults to <see cref="DefaultClientArtifactsProvider.Default"/> if not provided.</param>
    /// <param name="serviceProvider">Optional <see cref="IServiceProvider"/>. Defaults to <see cref="DefaultServiceProvider"/> if not provided.</param>
    /// <param name="identityProvider">Optional <see cref="IIdentityProvider"/>. Defaults to <see cref="BaseIdentityProvider"/> if not provided.</param>
    /// <param name="correlationIdAccessor">Optional <see cref="ICorrelationIdAccessor"/>. Defaults to <see cref="CorrelationIdAccessor"/> if not provided.</param>
    /// <param name="namespaceResolver">Optional <see cref="IEventStoreNamespaceResolver"/>. Defaults to <see cref="DefaultEventStoreNamespaceResolver"/> if not provided.</param>
    /// <param name="loggerFactory">Optional <see cref="ILoggerFactory"/>. Defaults to a no-op factory if not provided.</param>
    /// <param name="namingPolicy">Optional <see cref="INamingPolicy"/>. Defaults to <see cref="DefaultNamingPolicy"/> if not provided.</param>
    /// <exception cref="InvalidServerlessConfiguration">Thrown when serverless mode is on and the configuration is not valid.</exception>
    internal ChronicleClient(
        TimeProvider startupTimeProvider,
        IChronicleConnection connection,
        ChronicleOptions options,
        IClientArtifactsProvider? artifactsProvider = null,
        IServiceProvider? serviceProvider = null,
        IIdentityProvider? identityProvider = null,
        ICorrelationIdAccessor? correlationIdAccessor = null,
        IEventStoreNamespaceResolver? namespaceResolver = null,
        ILoggerFactory? loggerFactory = null,
        INamingPolicy? namingPolicy = null)
    {
        Options = options;
        _artifactsProvider = artifactsProvider ?? DefaultClientArtifactsProvider.Default;
        _serviceProvider = serviceProvider ?? new DefaultServiceProvider();
        _identityProvider = identityProvider ?? new BaseIdentityProvider();
        _correlationIdAccessor = correlationIdAccessor ?? new CorrelationIdAccessor();
        _namespaceResolver = namespaceResolver ?? new DefaultEventStoreNamespaceResolver();
        _loggerFactory = loggerFactory ?? new LoggerFactory();
        _namingPolicy = namingPolicy ?? new DefaultNamingPolicy();

        var result = InitializeInternal();
        CausationManager = result.CausationManager;
        _jsonSchemaGenerator = result.JsonSchemaGenerator;
        _concurrencyScopeStrategies = result.ConcurrencyScopeStrategies;
        _artifactActivator = result.ArtifactActivator;
        _eventTypeMigrators = new EventTypeMigrators(_artifactsProvider, _serviceProvider);
        _connection = connection;
        _startupTimeProvider = startupTimeProvider;
        if (ServerlessActivation.IsOn(options))
        {
            ServerlessActivation.RequireSkippedKeepAlive(connection);
        }

        _servicesAccessor = (_connection as IChronicleServicesAccessor)!;
        _connection.Lifecycle.OnDisconnected += _globalSeedRegistration.Reset;
    }

    /// <inheritdoc/>
    public ChronicleOptions Options { get; }

    /// <inheritdoc/>
    public ICausationManager CausationManager { get; }

    /// <inheritdoc/>
    public global::Cratis.Chronicle.Federation.IFederationEnrollments Federation => _federation ??= new global::Cratis.Chronicle.Federation.FederationEnrollments(_connection);

    /// <inheritdoc/>
    public global::Cratis.Chronicle.Federation.IFederationPolicies FederationPolicies => _federationPolicies ??= new global::Cratis.Chronicle.Federation.FederationPolicies(_connection);

    /// <summary>
    /// Gets the client lifetime token, cancelled once by <see cref="Dispose"/> and backed by a source that is never disposed.
    /// </summary>
    internal CancellationToken ClientLifetime => _lifetime.Token;

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _isDisposed, 1) == 1)
        {
            return;
        }

        try
        {
            _reactorDeliveryShutdown.Dispose();
        }
        finally
        {
            _lifetime.Cancel();
            CancelDeploymentFingerprintChecks();
            foreach (var eventStore in CreatedEventStores())
            {
                // Disposing the connection raises no disconnect, so the background registration retry must be stopped here.
                (eventStore as EventStore)?.StopBackgroundRegistrationRetry();
                (eventStore as EventStore)?.DetachManualStartupNotifications();
                eventStore.ReadModelReactors.Dispose();
                if (eventStore.Occurrences is IDisposable occurrences) occurrences.Dispose();
            }

            _connection.Lifecycle.OnDisconnected -= _globalSeedRegistration.Reset;
            _connection.Dispose();
        }
    }

    /// <inheritdoc/>
    public Task<IEventStore> GetEventStore(
        EventStoreName name,
        EventStoreNamespaceName? @namespace = null) => GetEventStore(name, @namespace, Options.RegistrationMode);

    /// <inheritdoc/>
    public async Task<IEventStore> GetEventStore(
        EventStoreName name,
        EventStoreNamespaceName? @namespace,
        RegistrationMode registrationMode)
    {
        @namespace ??= ObserverDeliveryContext.NamespaceFor(name) ?? _namespaceResolver.Resolve();
        var key = new EventStoreKey(name, @namespace, registrationMode);

        var entry = GetOrCreateStoreEntry(key);
        try
        {
            var eventStore = await entry.Open!.Value;
            if (eventStore is EventStore { IsRetired: true })
            {
                // Its namespace was removed while this client was disconnected. Start over with a new one, which
                // registers - and so creates the namespace - only because it is being used again.
                _eventStores.TryRemove(new KeyValuePair<EventStoreKey, EventStoreEntry>(key, entry));
                return await GetEventStore(name, @namespace, registrationMode);
            }

            if (eventStore is EventStore store && !IsCurrentStoreEntry(key, entry))
            {
                store.DetachManualStartupNotifications();
            }

            return eventStore;
        }
        catch
        {
            // Keep the verdict, not the abandoned store or the faulted task. A late waiter must not replace a retry.
            _eventStores.TryUpdate(key, EventStoreEntry.Failed, entry);
            throw;
        }
    }

    /// <inheritdoc/>
    public EventStoreStartupStatus GetStartupStatus(EventStoreName name, EventStoreNamespaceName @namespace, RegistrationMode registrationMode) =>
        Volatile.Read(ref _isDisposed) == 0 && _eventStores.TryGetValue(new(name, @namespace, registrationMode), out var entry)
            ? entry.Tracker?.Read() ?? EventStoreStartupTracker.FailedOpen
            : EventStoreStartupTracker.NotStarted;

    /// <inheritdoc/>
    public async Task<IEnumerable<EventStoreName>> GetEventStores(CancellationToken cancellationToken = default)
    {
        var eventStores = await (await _servicesAccessor.GetServices(cancellationToken)).EventStores.AllEventStores(new CallContext(new CallOptions(cancellationToken: cancellationToken))).EnsureSuccess();
        return eventStores.Select(_ => (EventStoreName)_.Name).ToArray();
    }

    /// <inheritdoc/>
    public void EvictEventStores()
    {
        foreach (var eventStore in CreatedEventStores())
        {
            // Drop the lifecycle handlers the EventStore constructor wired up so the shared
            // connection no longer fans out into this evicted instance. Without this, the next
            // reconnect would still run RegisterAll for every event store created in the lifetime
            // of the client, including those the caller no longer cares about.
            if (eventStore is EventStore store)
            {
                store.DetachAutomaticRegistration();
            }
            else
            {
                eventStore.Connection.Lifecycle.OnConnected -= eventStore.RegisterAll;
            }
        }
        _eventStores.Clear();
    }

    (ICausationManager CausationManager, IJsonSchemaGenerator JsonSchemaGenerator, IConcurrencyScopeStrategies ConcurrencyScopeStrategies, IClientArtifactsActivator ArtifactActivator) InitializeInternal()
    {
        ServerlessActivation.Apply(Options, ServerlessEnvironment.Resolve(_serviceProvider));

        if (Options.SoftwareVersion == DefaultSoftwareVersion)
        {
            _loggerFactory.CreateLogger<ChronicleClient>().SoftwareVersionIsDefault(Options.SoftwareVersion);
        }

        var causationManager = new CausationManager();
        causationManager.DefineRoot(new Dictionary<string, string>
        {
            { VersionMetadataKey, Options.SoftwareVersion },
            { CommitMetadataKey, Options.SoftwareCommit },
            { DotNetClientVersionMetadataKey, VersionInformation.GetChronicleClientVersion() },
            { DotNetClientCommitMetadataKey, VersionInformation.GetChronicleClientCommitSha() },
            { ProgramIdentifierMetadataKey, Options.ProgramIdentifier },
            { OperatingSystemMetadataKey, Environment.OSVersion.ToString() },
            { MachineNameMetadataKey, Environment.MachineName },
            { ProcessMetadataKey, Environment.ProcessPath ?? string.Empty }
        });

        var types = TypeUniverse.For(_serviceProvider);
        var complianceMetadataResolver = new ComplianceMetadataResolver(
            new DiscoveredInstancesOf<ICanProvideComplianceMetadataForType>(types, _serviceProvider),
            new DiscoveredInstancesOf<ICanProvideComplianceMetadataForProperty>(types, _serviceProvider));
        var securityMetadataResolver = new SecurityMetadataResolver(
            new DiscoveredInstancesOf<ICanProvideSecurityMetadataForType>(types, _serviceProvider),
            new DiscoveredInstancesOf<ICanProvideSecurityMetadataForProperty>(types, _serviceProvider));
        var jsonSchemaGenerator = new JsonSchemaGenerator(complianceMetadataResolver, securityMetadataResolver, _namingPolicy);
        var concurrencyScopeStrategies = new ConcurrencyScopeStrategies(Options.ConcurrencyOptions, _serviceProvider, _loggerFactory);
        var artifactActivator = new ClientArtifactsActivator(_serviceProvider, _loggerFactory);

        InitializeJsonSerializationOptions();

        return (causationManager, jsonSchemaGenerator, concurrencyScopeStrategies, artifactActivator);
    }

    ITokenProvider CreateTokenProvider(ChronicleOptions options, bool skipTlsValidation, X509Certificate2Collection? certificateAuthorities) =>
        TokenProviderFactory.Create(
            options,
            () => _connection is ChronicleConnection connection
                ? connection.CurrentServerAddress
                : options.ConnectionString.ServerAddress,
            skipTlsValidation,
            _loggerFactory,
            certificateAuthorities);

    void InitializeJsonSerializationOptions()
    {
        Options.JsonSerializerOptions = new JsonSerializerOptions(Options.JsonSerializerOptions)
        {
            PropertyNamingPolicy = _namingPolicy.JsonPropertyNamingPolicy,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            WriteIndented = false
        };
        Options.JsonSerializerOptions.Converters.Add(new ComplexKeyDictionaryJsonConverterFactory());
        Options.JsonSerializerOptions.Converters.Add(new EnumConverterFactory());
        Options.JsonSerializerOptions.Converters.Add(new EventSourceIdJsonConverterFactory());
        Options.JsonSerializerOptions.Converters.Add(new EnumerableConceptAsJsonConverterFactory());
        Options.JsonSerializerOptions.Converters.Add(new ConceptAsJsonConverterFactory());
        Options.JsonSerializerOptions.Converters.Add(new DateOnlyJsonConverter());
        Options.JsonSerializerOptions.Converters.Add(new TimeOnlyJsonConverter());
        Options.JsonSerializerOptions.Converters.Add(new TypeJsonConverter());
        Options.JsonSerializerOptions.Converters.Add(new UriJsonConverter());
        Options.JsonSerializerOptions.Converters.Add(new PointJsonConverter());
        Options.JsonSerializerOptions.Converters.Add(new LineStringJsonConverter());
        Options.JsonSerializerOptions.Converters.Add(new PolygonJsonConverter());
        Options.JsonSerializerOptions.Converters.Add(new EnumerableModelWithIdToConceptOrPrimitiveEnumerableConverterFactory());
        Options.JsonSerializerOptions.WithDeclaredCollectionsNeverNull();
    }

    void ReportServerlessStartup(EventStore eventStore)
    {
        if (Interlocked.Exchange(ref _serverlessReported, 1) == 1)
        {
            return;
        }

        var logger = _loggerFactory.CreateLogger<ChronicleClient>();
        var plan = eventStore.DeliveryPlan;
        if (ServerlessActivation.IsOn(Options))
        {
            var level = ServerlessEnvironment.IsDevelopment(ServerlessEnvironment.Resolve(_serviceProvider)) ? LogLevel.Information : LogLevel.Warning;
            logger.ServerlessDowngrades(level, string.Join("; ", ServerlessDowngrades.Describe(plan, Options)));
        }
        else if (ServerlessEnvironmentHints.Detect(Environment.GetEnvironmentVariable) is { } variable && plan is { Stream.Count: > 0 })
        {
            logger.ServerlessHostDetected(variable, plan.Stream.Count);
        }

        if (plan is { UnknownOverrides.Count: > 0 })
        {
            logger.UnknownObserverDeliveryOverrides(string.Join(", ", plan.UnknownOverrides));
        }
    }

    void ScheduleDeploymentFingerprintCheck(EventStore eventStore)
    {
        if (!DeploymentFingerprintCheck.IsEnabled(Options)) return;
        lock (_deploymentCheckLock)
        {
            if (Volatile.Read(ref _isDisposed) != 0) return;
            _deploymentCheckCancellation ??= new();
            var token = _deploymentCheckCancellation.Token;
            var generation = Options.Serverless.DeploymentGeneration;
            var loggerFactory = _loggerFactory;
            var check = _deploymentChecks.GetOrAdd(
                eventStore.Name,
                static (_, state) => new(
                    () =>
                    {
                        // Do not inherit preparation's AsyncLocal lease ownership.
                        if (ExecutionContext.IsFlowSuppressed())
                        {
                            return Task.Run(() => DeploymentFingerprintCheck.Run(state.eventStore, state.generation, state.loggerFactory, state.token));
                        }
                        Task task;
                        using (ExecutionContext.SuppressFlow())
                        {
                            task = Task.Run(() => DeploymentFingerprintCheck.Run(state.eventStore, state.generation, state.loggerFactory, state.token));
                        }
                        return task;
                    },
                    LazyThreadSafetyMode.ExecutionAndPublication),
                (eventStore, generation, loggerFactory, token));
            _ = check.Value;
        }
    }

    void CancelDeploymentFingerprintChecks()
    {
        lock (_deploymentCheckLock)
        {
            _deploymentCheckCancellation?.Cancel();
            _deploymentCheckCancellation?.Dispose();
        }
    }

    EventStoreEntry GetOrCreateStoreEntry(EventStoreKey key)
    {
        while (true)
        {
            var entry = _eventStores.GetOrAdd(key, static (storeKey, client) => client.CreateStoreEntry(storeKey), this);
            if (entry.Open is not null) return entry;

            var replacement = CreateStoreEntry(key);
            if (_eventStores.TryUpdate(key, replacement, entry)) return replacement;
        }
    }

    bool IsCurrentStoreEntry(EventStoreKey key, EventStoreEntry expected) =>
        Volatile.Read(ref _isDisposed) == 0 && _eventStores.TryGetValue(key, out var actual) && ReferenceEquals(actual, expected);

    EventStoreEntry CreateStoreEntry(EventStoreKey key)
    {
        var tracker = new EventStoreStartupTracker(_startupTimeProvider);

        // Publish the task without running synchronous construction or discovery under the Lazy lock.
        return new(tracker, new(() => Task.Run(() => CreateEventStore(key, tracker)), LazyThreadSafetyMode.ExecutionAndPublication));
    }

    async Task<IEventStore> CreateEventStore(EventStoreKey key, EventStoreStartupTracker tracker)
    {
        var reactorSideEffectHandlers = new ReactorSideEffectHandlers(
            new EventStoreReactorSideEffectHandlerInstances(_serviceProvider, _loggerFactory.CreateLogger<EventStoreReactorSideEffectHandlerInstances>()));

        var eventStore = new EventStore(
            key.Name,
            key.Namespace,
            _connection,
            _artifactsProvider,
            _eventTypeMigrators,
            _correlationIdAccessor,
            _concurrencyScopeStrategies,
            CausationManager,
            _identityProvider,
            _jsonSchemaGenerator,
            _namingPolicy,
            _serviceProvider,
            reactorSideEffectHandlers,
            _artifactActivator,
            Options.AutoDiscoverAndRegister,
            Options.JsonSerializerOptions,
            Options.EnableEventTypeGenerationValidation,
            Microsoft.Extensions.Options.Options.Create(Options),
            _loggerFactory,
            key.RegistrationMode,
            tracker,
            reactorDeliveryShutdown: _reactorDeliveryShutdown,
            clientLifetime: _lifetime.Token);
        eventStore.UseGlobalSeedRegistration(_globalSeedRegistration);
        eventStore.ScopeOpener = (scopedNamespace, branch) => OpenScope(key, scopedNamespace, branch);
        if (_branchNames.TryGetValue((key.Name.Value, key.Namespace.Value), out var branchName))
        {
            eventStore.RunInBranch(branchName);
        }

        try
        {
            await DiscoverConnectAndRegister(eventStore);
            ScheduleDeploymentFingerprintCheck(eventStore);
            return eventStore;
        }
        catch
        {
            tracker.FailOpen();
            eventStore.ReleaseAfterFailedCreation();
            throw;
        }
    }

    /// <summary>
    /// Open the event store as seen from within a rehearsal or branch of an event store this client created.
    /// </summary>
    /// <param name="parent">The <see cref="EventStoreKey"/> of the event store the rehearsal or branch belongs to.</param>
    /// <param name="scopedNamespace">The <see cref="EventStoreNamespaceName"/> the rehearsal or branch is addressed as.</param>
    /// <param name="branch">The <see cref="Branches.BranchName"/> of a branch, deciding which reactors run in it; null for a rehearsal.</param>
    /// <returns>The <see cref="IEventStore"/>.</returns>
    Task<IEventStore> OpenScope(EventStoreKey parent, EventStoreNamespaceName scopedNamespace, Branches.BranchName? branch)
    {
        if (branch is not null)
        {
            _branchNames.TryAdd((parent.Name.Value, scopedNamespace.Value), branch);
        }

        return GetEventStore(parent.Name, scopedNamespace, parent.RegistrationMode);
    }

    async Task DiscoverConnectAndRegister(EventStore eventStore)
    {
        if (Options.AutoDiscoverAndRegister)
        {
            await eventStore.DiscoverAll();
        }

        ReportServerlessStartup(eventStore);
        await _connection.Connect();
        if (Options.AutoDiscoverAndRegister && _connection.Lifecycle.IsConnected && !eventStore.Registration.HasRun)
        {
            // Only a connected transport can register; the first connect may still be waiting on its watchdog.
            // Connect may have reused an already-connected transport without firing the new store's callback.
            await eventStore.RegisterAll();
        }
        else if (!Options.AutoDiscoverAndRegister)
        {
            await eventStore.AwaitManualStartupRegistration();
        }
    }

    /// <summary>
    /// The event stores that have actually been created, for the callers that need the instances rather than the
    /// promise of them.
    /// </summary>
    /// <returns>Every event store whose construction has completed successfully.</returns>
    /// <remarks>
    /// A cached entry is a promise of an event store rather than one: it may still be under construction, and it may
    /// have faulted. Reading <c language="csharp">.Value.Result</c> on either would block or rethrow, in a disposal path that has to
    /// finish. So only the ones that completed are handed back - the rest have nothing to dispose or detach anyway.
    /// </remarks>
    IEnumerable<IEventStore> CreatedEventStores() =>
        _eventStores.Values
            .Select(_ => _.Open)
            .Where(_ => _ is { IsValueCreated: true } && _.Value.IsCompletedSuccessfully)
            .Select(_ => _!.Value.Result);

    sealed class EventStoreEntry(EventStoreStartupTracker? tracker, Lazy<Task<IEventStore>>? open)
    {
        internal static EventStoreEntry Failed { get; } = new(null, null);

        internal EventStoreStartupTracker? Tracker { get; } = tracker;

        internal Lazy<Task<IEventStore>>? Open { get; } = open;
    }

    record EventStoreKey(EventStoreName Name, EventStoreNamespaceName Namespace, RegistrationMode RegistrationMode);
}
