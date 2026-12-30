// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Diagnostics;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.Captures;
using Cratis.Chronicle.Contracts.Clients;
using Cratis.Chronicle.Contracts.Compliance;
using Cratis.Chronicle.Contracts.Events.Constraints;
using Cratis.Chronicle.Contracts.EventSources;
using Cratis.Chronicle.Contracts.EventStores;
using Cratis.Chronicle.Contracts.EventTypes;
using Cratis.Chronicle.Contracts.ExternalServices;
using Cratis.Chronicle.Contracts.Host;
using Cratis.Chronicle.Contracts.Identities;
using Cratis.Chronicle.Contracts.Jobs;
using Cratis.Chronicle.Contracts.Namespaces;
using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Contracts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Contracts.Observation.Reactors;
using Cratis.Chronicle.Contracts.Observation.Reducers;
using Cratis.Chronicle.Contracts.Observation.Webhooks;
using Cratis.Chronicle.Contracts.Projections;
using Cratis.Chronicle.Contracts.Recommendations;
using Cratis.Chronicle.Contracts.Security;
using Cratis.Chronicle.Contracts.Seeding;
using Cratis.Execution;
using Cratis.Tasks;
using DnsClient;
using Grpc.Core;
using Grpc.Core.Interceptors;
using Grpc.Net.Client;
using Microsoft.Extensions.Logging;
using ProtoBuf.Grpc;
using ProtoBuf.Grpc.Client;

namespace Cratis.Chronicle.Connections;

/// <summary>
/// Represents an implementation of <see cref="IChronicleConnection"/>.
/// </summary>
public sealed class ChronicleConnection : IChronicleConnection, IChronicleServicesAccessor, IGetServicesAsynchronously, IKernelCapabilities, IKernelServerVersion, IKernelCompatibilityCheck, IConnectionKeepAlive
{
    /// <summary>
    /// How many times in a row resolving the servers fails before it is logged as an error rather than a warning.
    /// </summary>
    internal const int ResolutionFailuresBeforeError = 10;

    static readonly TimeSpan _startGracePeriod = TimeSpan.FromMilliseconds(100);
    static readonly CompatibilityState _unknownCompatibility = new([], false, null);
    static readonly TimeSpan _firstCompatibilityRepeatDelay = TimeSpan.FromSeconds(1);
    static readonly TimeSpan _longestCompatibilityRepeatDelay = TimeSpan.FromSeconds(30);
    static readonly TimeSpan _compatibilityRepeatCallDeadline = TimeSpan.FromSeconds(30);

    readonly ChronicleConnectionString _connectionString;
    readonly int _connectTimeout;
    readonly int? _maxReceiveMessageSize;
    readonly int? _maxSendMessageSize;
    readonly ICorrelationIdAccessor _correlationIdAccessor;
    readonly CancellationToken _cancellationToken;
    readonly ILogger<ChronicleConnection> _logger;
    readonly ILoggerFactory _loggerFactory;
    readonly string? _certificatePath;
    readonly string? _certificatePassword;
    readonly ITokenProvider _tokenProvider;
    readonly bool _skipTlsValidation;
    readonly X509Certificate2Collection? _certificateAuthorities;
    readonly bool _skipCompatibilityCheck;
    readonly bool _skipKeepAlive;
    readonly IChronicleServerAddressResolver _serverAddressResolver;
    readonly ILoadBalancerStrategy _loadBalancerStrategy;
    readonly ConnectionWatchdog _watchDog;
    readonly SessionResetPolicy _sessionResetPolicy;
    readonly TimeProvider _timeProvider;
    readonly Lock _attemptGate = new();
    readonly Lock _tokenRefreshGate = new();
    readonly HashSet<ChronicleServerAddress> _ledProbe = [];
    ConnectGate _connectGate = new();
    Task _tokenRefresh = Task.CompletedTask;
    ChronicleServerAddress? _currentServerAddress;
    volatile CompatibilityState _compatibility = _unknownCompatibility;
#pragma warning disable CA2213 // Disposal uses local snapshots detached under _attemptGate.
    GrpcChannel? _channel;
    IDisposable? _keepAliveSubscription;
    CancellationTokenSource? _compatibilityRepeatCancellation;
#pragma warning restore CA2213
    IServices _services;
    bool _servicesMatchCurrentChannel;
    bool _stopping;
    TaskCompletionSource? _connectTcs;
    Task? _keepAliveAnswer;
    KeepAliveEnd _keepAliveEnd;
    ChronicleServerAddress? _establishedKeepAliveAddress;
    ChronicleServerAddress? _lastDroppedAddress;
    bool _lastAttemptReachedNoServer;
    DateTimeOffset? _lastConnectFailure;
    int _consecutiveResolutionFailures;
    KernelStatus _kernelStatus;
    bool _hasEverConnected;
    volatile string _attemptPhase = "idle";
    volatile string? _attemptEndpoint;
    volatile bool _runningConnectedHandlers;

    /// <summary>
    /// Initializes a new instance of the <see cref="ChronicleConnection"/> class.
    /// </summary>
    /// <param name="connectionString"><see cref="ChronicleConnectionString"/> to connect with.</param>
    /// <param name="connectTimeout">Timeout when connecting in seconds.</param>
    /// <param name="maxReceiveMessageSize">Maximum receive message size in bytes.</param>
    /// <param name="maxSendMessageSize">Maximum send message size in bytes.</param>
    /// <param name="connectionLifecycle"><see cref="IConnectionLifecycle"/> for when connection state changes.</param>
    /// <param name="tasks"><see cref="ITaskFactory"/> to create tasks with.</param>
    /// <param name="correlationIdAccessor"><see cref="ICorrelationIdAccessor"/> to access the correlation ID.</param>
    /// <param name="loggerFactory">Logger factory for creating loggers.</param>
    /// <param name="cancellationToken">The clients <see cref="CancellationToken"/>.</param>
    /// <param name="logger"><see cref="ILogger{TCategoryName}"/> for diagnostics.</param>
    /// <param name="skipTlsValidation">Whether to skip TLS certificate validation for the connection.</param>
    /// <param name="certificatePath">Optional path to the certificate file.</param>
    /// <param name="certificatePassword">Optional password for the certificate file.</param>
    /// <param name="tokenProvider"><see cref="ITokenProvider"/> for authentication.</param>
    /// <param name="skipCompatibilityCheck">Whether to skip the server compatibility check on connect. Useful for short-lived clients like CLIs.</param>
    /// <param name="skipKeepAlive">Whether to skip the keep-alive handshake on connect. Useful for short-lived clients like CLIs.</param>
    /// <param name="serverAddressResolver">Optional <see cref="IChronicleServerAddressResolver"/> for resolving server addresses. Defaults to <see cref="ChronicleServerAddressResolver"/>.</param>
    /// <param name="loadBalancerStrategy">Optional <see cref="ILoadBalancerStrategy"/> for selecting among multiple servers. Defaults to the strategy named by the connection string, or least-connections.</param>
    /// <param name="timeProvider">Optional <see cref="TimeProvider"/> used to time the back-off after a failed connect. Defaults to the system clock.</param>
    /// <remarks>
    /// Certificate authorities set by the connection string's <see cref="ChronicleConnectionString.CaCertificatePath"/> are loaded here, once for the connection.
    /// </remarks>
    /// <exception cref="CertificateAuthorityDoesNotExist">Thrown when the connection string's CA certificate file does not exist.</exception>
    /// <exception cref="InvalidCertificateAuthority">Thrown when the connection string's CA certificate file cannot be read or contains no certificates.</exception>
#pragma warning disable CA1068 // CancellationToken parameters must come last
    public ChronicleConnection(
        ChronicleConnectionString connectionString,
        int connectTimeout,
        int? maxReceiveMessageSize,
        int? maxSendMessageSize,
        IConnectionLifecycle connectionLifecycle,
        ITaskFactory tasks,
        ICorrelationIdAccessor correlationIdAccessor,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken,
        ILogger<ChronicleConnection> logger,
        bool skipTlsValidation,
        string? certificatePath = null,
        string? certificatePassword = null,
        ITokenProvider? tokenProvider = null,
        bool skipCompatibilityCheck = false,
        bool skipKeepAlive = false,
        IChronicleServerAddressResolver? serverAddressResolver = null,
        ILoadBalancerStrategy? loadBalancerStrategy = null,
        TimeProvider? timeProvider = null)
        : this(
            connectionString,
            connectTimeout,
            maxReceiveMessageSize,
            maxSendMessageSize,
            connectionLifecycle,
            tasks,
            correlationIdAccessor,
            loggerFactory,
            cancellationToken,
            logger,
            skipTlsValidation,
            certificatePath,
            certificatePassword,
            tokenProvider,
            skipCompatibilityCheck,
            skipKeepAlive,
            serverAddressResolver,
            loadBalancerStrategy,
            timeProvider,
            string.IsNullOrEmpty(connectionString.CaCertificatePath) ? null : CertificateLoader.LoadCertificateAuthorities(connectionString.CaCertificatePath))
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ChronicleConnection"/> class with already loaded certificate authorities
    /// and the session reset settings the Chronicle client gives the connection it builds itself.
    /// </summary>
    /// <param name="connectionString"><see cref="ChronicleConnectionString"/> to connect with.</param>
    /// <param name="connectTimeout">Timeout when connecting in seconds.</param>
    /// <param name="maxReceiveMessageSize">Maximum receive message size in bytes.</param>
    /// <param name="maxSendMessageSize">Maximum send message size in bytes.</param>
    /// <param name="connectionLifecycle"><see cref="IConnectionLifecycle"/> for when connection state changes.</param>
    /// <param name="tasks"><see cref="ITaskFactory"/> to create tasks with.</param>
    /// <param name="correlationIdAccessor"><see cref="ICorrelationIdAccessor"/> to access the correlation ID.</param>
    /// <param name="loggerFactory">Logger factory for creating loggers.</param>
    /// <param name="cancellationToken">The clients <see cref="CancellationToken"/>.</param>
    /// <param name="logger"><see cref="ILogger{TCategoryName}"/> for diagnostics.</param>
    /// <param name="skipTlsValidation">Whether to skip TLS certificate validation for the connection.</param>
    /// <param name="certificatePath">Optional path to the certificate file.</param>
    /// <param name="certificatePassword">Optional password for the certificate file.</param>
    /// <param name="tokenProvider"><see cref="ITokenProvider"/> for authentication.</param>
    /// <param name="skipCompatibilityCheck">Whether to skip the server compatibility check on connect.</param>
    /// <param name="skipKeepAlive">Whether to skip the keep-alive handshake on connect.</param>
    /// <param name="serverAddressResolver">Optional <see cref="IChronicleServerAddressResolver"/> for resolving server addresses.</param>
    /// <param name="loadBalancerStrategy">Optional <see cref="ILoadBalancerStrategy"/> for selecting among multiple servers.</param>
    /// <param name="timeProvider">Optional <see cref="TimeProvider"/> used to time the back-off after a failed connect.</param>
    /// <param name="certificateAuthorities">Certificate authorities the server certificate must chain to when validation is enabled; <see langword="null"/> uses the system trust store.</param>
    /// <param name="sessionResetOptions">Options for observer-reported session resets; <see langword="null"/> uses the <see cref="SessionResetOptions"/> defaults.</param>
    /// <param name="maximumRefusalGap">Maximum gap between reports that count toward the same lasting refusal; <see langword="null"/> uses two minutes.</param>
    /// <remarks>
    /// Use this constructor when registering an <see cref="IChronicleConnection"/> of your own, so the connection honours the configured
    /// session reset settings and trusts the configured certificate authorities. The connection string's
    /// <see cref="ChronicleConnectionString.CaCertificatePath"/> is not loaded here; load it with <see cref="CertificateLoader.LoadCertificateAuthorities"/> and pass the result in <paramref name="certificateAuthorities"/>.
    /// </remarks>
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider declaring as nullable.
    public ChronicleConnection(
        ChronicleConnectionString connectionString,
        int connectTimeout,
        int? maxReceiveMessageSize,
        int? maxSendMessageSize,
        IConnectionLifecycle connectionLifecycle,
        ITaskFactory tasks,
        ICorrelationIdAccessor correlationIdAccessor,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken,
        ILogger<ChronicleConnection> logger,
        bool skipTlsValidation,
        string? certificatePath,
        string? certificatePassword,
        ITokenProvider? tokenProvider,
        bool skipCompatibilityCheck,
        bool skipKeepAlive,
        IChronicleServerAddressResolver? serverAddressResolver,
        ILoadBalancerStrategy? loadBalancerStrategy,
        TimeProvider? timeProvider,
        X509Certificate2Collection? certificateAuthorities,
        SessionResetOptions? sessionResetOptions = null,
        TimeSpan? maximumRefusalGap = null)
    {
        EnsureClientCredentialsUseTls(connectionString);

        _timeProvider = timeProvider ?? TimeProvider.System;
        _skipTlsValidation = skipTlsValidation;
        _certificateAuthorities = certificateAuthorities;
        _skipCompatibilityCheck = skipCompatibilityCheck;
#pragma warning disable CHRX0001 // The serverless switch is experimental; the connection honours it internally.
        _skipKeepAlive = skipKeepAlive || connectionString.SkipKeepAlive || connectionString.Serverless;
#pragma warning restore CHRX0001
        _connectionString = connectionString;
        _connectTimeout = connectTimeout;
        _maxReceiveMessageSize = maxReceiveMessageSize;
        _maxSendMessageSize = maxSendMessageSize;
        Lifecycle = connectionLifecycle;
        _correlationIdAccessor = correlationIdAccessor;
        _cancellationToken = cancellationToken;
        _logger = logger;
        _loggerFactory = loggerFactory;
        if (ServerCertificateValidationWarning.AppliesTo(skipTlsValidation, connectionString))
        {
            _logger.ServerCertificateValidationDisabled(connectionString.Redacted);
        }

        _certificatePath = certificatePath;
        _certificatePassword = certificatePassword;
        _tokenProvider = tokenProvider ?? new NoOpTokenProvider();
        _serverAddressResolver = serverAddressResolver ?? new ChronicleServerAddressResolver();
        _loadBalancerStrategy = loadBalancerStrategy ?? LoadBalancerStrategies.Create(connectionString.LoadBalancer, skipTlsValidation, connectionString.DisableTls, _certificateAuthorities);
        _watchDog = new ConnectionWatchdog(
            tasks,
            OnSessionDropped,
            Reconnect,
            loggerFactory.CreateLogger<ConnectionWatchdog>(),
            cancellationToken,
            _timeProvider)
        {
            DiagnosticContext = DescribeAttempt,
            TryConsumeKeepAliveEnd = TryConsumeKeepAliveEnd
        };

        _sessionResetPolicy = new(
            sessionResetOptions ?? new(),
            maximumRefusalGap ?? SessionResetPolicy.DefaultMaximumRefusalGap,
            _timeProvider,
            Random.Shared.NextDouble,
            tasks,
            () => Lifecycle.ConnectionId,
            RequestReconnect,
            _logger,
            _cancellationToken);

        _cancellationToken.Register(() => DisposeCurrentAttempt(stopping: true, shutdownChannel: true));
    }
#pragma warning restore CA1068 // CancellationToken parameters must come last
#pragma warning restore CS8618

    enum KeepAliveEnd
    {
        None = 0,
        Pending = 1,
        Consumed = 2
    }

    /// <inheritdoc/>
    public IConnectionLifecycle Lifecycle { get; }

    /// <summary>
    /// Gets the <see cref="ChronicleServerAddress"/> the connection is currently using, or the
    /// first configured address when no connection has been established yet.
    /// </summary>
    public ChronicleServerAddress CurrentServerAddress => _currentServerAddress ?? _connectionString.ServerAddress;

    /// <inheritdoc/>
    public IReadOnlyCollection<string> Capabilities => _compatibility.Capabilities;

    /// <inheritdoc/>
    public bool CapabilitiesAreKnown => _compatibility.CapabilitiesAreKnown;

    /// <inheritdoc/>
    Version? IKernelServerVersion.ServerVersion => _compatibility.ServerVersion;

    /// <inheritdoc/>
    bool IKernelCompatibilityCheck.IsSkipped => _skipCompatibilityCheck;

    /// <inheritdoc/>
    bool IConnectionKeepAlive.IsSkipped => _skipKeepAlive;

    /// <inheritdoc/>
    IServices IChronicleServicesAccessor.Services
    {
        get
        {
            ClientStopping.ThrowIfCancellationRequested();
            ConnectIfNotConnected();
            ClientStopping.ThrowIfCancellationRequested();
            return _services;
        }
    }

    /// <summary>
    /// Gets a value indicating whether observation is carried over one stream for every reactor and reducer when the kernel
    /// advertises <see cref="Contracts.Clients.KernelCapabilities.MultiplexedObservation"/>. Against a kernel that does not,
    /// every reactor and reducer keeps its own stream whatever this is.
    /// </summary>
    public bool MultiplexObservation { get; init; } = true;

    /// <summary>
    /// Gets the default deadline for unary calls that do not supply one. Known long-running calls are exempt.
    /// Use <see cref="Timeout.InfiniteTimeSpan"/> to disable the default.
    /// </summary>
    public TimeSpan DefaultCallDeadline
    {
        get;
        init
        {
            CallDeadlineInterceptor.EnsureValid(value);
            field = value;
        }
    } = CallDeadlineInterceptor.DefaultDeadline;

    /// <summary>
    /// Gets the owning client's shutdown signal, which stops new service calls before the transport is disposed.
    /// </summary>
    internal CancellationToken ClientStopping { get; init; }

    /// <summary>
    /// Gets the longest a connect attempt waits for one server to complete its handshake while another server is
    /// still untried. Each such server also gets no more than its even share of what remains of the connect timeout,
    /// so every server is tried within one attempt. The last untried server gets whatever remains.
    /// </summary>
    internal TimeSpan EndpointHandshakeTimeout { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Gets how long a keep-alive answer can run before the call is canceled.
    /// </summary>
    /// <remarks>
    /// Shorter than the kernel's default staleness lapse (stale threshold minus the keep-alive interval, 4 seconds), so a
    /// stalled answer is given up in time for the next keep-alive's answer to keep the session alive.
    /// </remarks>
    internal TimeSpan KeepAliveAnswerTimeout { get; init; } = TimeSpan.FromSeconds(3);

    /// <summary>
    /// Gets the scheduler for dispatching keep-alive answers off the receive thread.
    /// </summary>
    internal Func<Func<Task>, Task> RunKeepAliveAnswer { get; init; } = Task.Run;

    /// <summary>
    /// Gets the longest a connect attempt holds the connect lock while the connected handlers run. Registration of the
    /// artifacts is a connected handler and can legitimately take long against a busy kernel, but it must not pin the
    /// lock for as long as it takes: past this the lock is released and the handlers carry on in the background.
    /// </summary>
    internal TimeSpan ConnectedHandlersTimeout { get; init; } = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Gets the latest repeat of an unanswered compatibility check. Specs await it to observe that repeating has ended.
    /// </summary>
    internal Task CompatibilityCheckRepeat { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// Gets how the connection service for a server is created. Specs replace this to fake the keep-alive stream per server.
    /// </summary>
    internal Func<ChronicleServerAddress, CallInvoker, IConnectionService>? ConnectionServiceFactory { get; init; }

    /// <summary>
    /// Gets how the HTTP handler of each new channel is wrapped. Specs replace this to observe which transport a channel owns and when it is disposed.
    /// </summary>
    internal Func<SocketsHttpHandler, HttpMessageHandler>? HttpHandlerWrapper { get; init; }

    /// <summary>
    /// Gets whether there is a connection to use: the lifecycle is connected, or this attempt has the services of
    /// its channel and is running the connected handlers.
    /// </summary>
    /// <remarks>
    /// The handlers register artifacts and so need the services. The lifecycle is flagged connected before they run for
    /// that reason, but a dropped session flags it disconnected again while they are still running, and a handler
    /// that then asked for the services waited for the connect lock held by the very attempt that is waiting for the
    /// handler. The attempt's own services are usable meanwhile, so they are handed out instead of waiting.
    /// </remarks>
    bool IsEstablished => Lifecycle.IsConnected || (_runningConnectedHandlers && _servicesMatchCurrentChannel);

    /// <inheritdoc/>
    public async ValueTask<IServices> GetServices(CancellationToken cancellationToken)
    {
        ClientStopping.ThrowIfCancellationRequested();
        cancellationToken.ThrowIfCancellationRequested();
        if (!IsEstablished)
        {
            await Connect().WaitAsync(cancellationToken);
            ClientStopping.ThrowIfCancellationRequested();
            EnsureServicesMatchCurrentChannel();
        }

        return _services;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        DisposeCurrentAttempt(stopping: true);
        if (_tokenProvider is IDisposable disposableTokenProvider)
        {
            disposableTokenProvider.Dispose();
        }
        if (_loadBalancerStrategy is IDisposable disposableLoadBalancerStrategy)
        {
            disposableLoadBalancerStrategy.Dispose();
        }
    }

    /// <inheritdoc/>
    /// <exception cref="ConnectionTimedOut">Thrown when the connect attempt, or the wait for one already in flight, exceeds the connect timeout.</exception>
    /// <exception cref="ConnectionUnavailable">Thrown when a recent attempt failed and the back-off after it has not elapsed yet.</exception>
    /// <remarks>
    /// Every failure mode here has to end in a return or a throw. A client whose reconnect never completes used to
    /// absorb the thread of every caller instead: the connect lock was waited on without a deadline, so callers
    /// queued behind each attempt as well as their own, and an arrival rate above the connect timeout grew that
    /// queue without bound (#3948).
    /// </remarks>
    public Task Connect() => Connect(respectFailureBackoff: true);

    /// <inheritdoc/>
    public void RequestReconnect() => _watchDog.RequestReconnect();

    /// <inheritdoc/>
    public void ReportRefusal(ConnectionId connectionId) => _sessionResetPolicy.ReportRefusal(connectionId);

    /// <inheritdoc/>
    public void ReportSessionLost(ConnectionId connectionId) => _sessionResetPolicy.ReportSessionLost(connectionId);

    /// <summary>
    /// Gives the calls of a repeated compatibility check their own deadline and cancellation, which the contract
    /// operations have no way to take.
    /// </summary>
    /// <param name="callInvoker">The call invoker of the channel.</param>
    /// <param name="cancellationToken">The token that cancels the calls.</param>
    /// <returns>The bounded call invoker.</returns>
    /// <remarks>
    /// Interceptors added last run first, so the authentication interceptor sees both and stops waiting for a token.
    /// </remarks>
    internal static CallInvoker BoundRepeatedCalls(CallInvoker callInvoker, CancellationToken cancellationToken) => callInvoker
        .Intercept(new CallDeadlineInterceptor(_compatibilityRepeatCallDeadline, TimeProvider.System))
        .Intercept(new CallCancellationInterceptor(cancellationToken));

    /// <summary>
    /// Decides how reactors and reducers observe: over one multiplexed stream when it is enabled and the kernel advertises it,
    /// otherwise over one stream each, which is all an older kernel serves.
    /// </summary>
    /// <param name="perObserver">The services with one stream per reactor and reducer.</param>
    /// <param name="enabled">Whether multiplexed observation is enabled.</param>
    /// <param name="capabilities">The capabilities the kernel advertised.</param>
    /// <param name="multiplexedObservation">Creates the proxy of the kernel's multiplexed observation. Only called when it is used.</param>
    /// <param name="loggerFactory">The <see cref="ILoggerFactory"/> for the shared channel.</param>
    /// <param name="lifetime">The lifetime that bounds the shared call.</param>
    /// <returns>The services to use.</returns>
    internal static Services ChooseObservation(
        Services perObserver,
        bool enabled,
        IReadOnlyCollection<string> capabilities,
        Func<Multiplexed.IMultiplexedObservationTransport> multiplexedObservation,
        ILoggerFactory loggerFactory,
        CancellationToken lifetime = default)
    {
        if (!enabled || !capabilities.Contains(Contracts.Clients.KernelCapabilities.MultiplexedObservation))
        {
            return perObserver;
        }

        var channel = new Multiplexed.MultiplexedObservationChannel(
            multiplexedObservation(),
            loggerFactory.CreateLogger<Multiplexed.MultiplexedObservationChannel>())
        {
            Lifetime = lifetime
        };
        return perObserver with
        {
            Reactors = new Multiplexed.MultiplexedReactors(perObserver.Reactors, channel),
            Reducers = new Multiplexed.MultiplexedReducers(channel)
        };
    }

    /// <summary>
    /// Reconnect on behalf of the watchdog, which must always get to attempt.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// The watchdog is the thing that recovers the connection, and it paces itself with its own backoff. Holding it
    /// to the caller-facing one meant it was refused before it dialed anything, so it burned its attempts on a
    /// connection that could then never come back - every later call kept failing against a kernel that was
    /// reachable again.
    /// </remarks>
    internal async Task Reconnect() => await Connect(respectFailureBackoff: false);

    /// <summary>
    /// Handles a timed-out connection attempt, failing the caller only after a connection has been established.
    /// </summary>
    /// <exception cref="ConnectionTimedOut">Thrown when an established connection times out.</exception>
    internal void HandleConnectTimedOut() => HandleConnectTimedOut(DescribeCurrentEndpoint());

    /// <summary>
    /// Asks the server whether it still serves what this client expects, and refuses to connect when it does not.
    /// </summary>
    /// <param name="connectionService">The connection service to ask.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="IncompatibleServerException">Thrown when the server no longer serves this client's contracts.</exception>
    /// <remarks>
    /// The comparison itself is the server's, not this client's - Chronicle has clients in four languages and only
    /// two of those can build a descriptor set at runtime, so every client ships the one its contracts package was
    /// built with and the server does the one comparison. See <c language="csharp">Source/Kernel/Compatibility</c>.
    /// </remarks>
    internal Task CheckCompatibility(IConnectionService connectionService) => CheckCompatibilityFor(connectionService, null);

    /// <summary>
    /// Gives work that was just moved off this thread a moment, in real time, to get going before the attempt's own clock is watched.
    /// </summary>
    /// <param name="started">The work that was started.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// The attempt budget is measured by the time provider, but moving work to the thread pool takes real time that must not count against it.
    /// </remarks>
    static async Task AllowToStart(Task started)
    {
        if (started.IsCompleted)
        {
            return;
        }

        using var grace = new CancellationTokenSource();
        await Task.WhenAny(started, Task.Delay(_startGracePeriod, TimeProvider.System, grace.Token));
        await grace.CancelAsync();
    }

    static void EnsureClientCredentialsUseTls(ChronicleConnectionString connectionString)
    {
        if (connectionString.DisableTls && connectionString.AuthenticationMode == AuthenticationMode.ClientCredentials)
        {
            throw new ClientCredentialsRequireTls();
        }
    }

    static void DisposeTransport((GrpcChannel? Channel, IDisposable? Subscription) transport, bool shutdownChannel = false)
    {
        if (shutdownChannel)
        {
            transport.Subscription?.Dispose();
            transport.Channel?.ShutdownAsync().GetAwaiter().GetResult();
        }

        transport.Channel?.Dispose();
        if (!shutdownChannel)
        {
            transport.Subscription?.Dispose();
        }
    }

    /// <summary>
    /// Connects, moving to the thread pool first when the caller runs on a scheduler of its own.
    /// </summary>
    /// <param name="respectFailureBackoff">Whether to fail fast while the back-off after a failed attempt runs.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// The rest of a connect is scheduled back onto the caller's scheduler. A caller that blocks on it - the synchronous
    /// <see cref="IChronicleServicesAccessor.Services"/> from an Orleans grain turn, or from anything with a synchronization
    /// context - blocks the very thread that continuation needs. When the connect lock was handed to such a caller, it
    /// held the lock forever without ever starting an attempt, and every later connect, the watchdog's included, timed out
    /// waiting for it (#6550).
    /// </remarks>
    Task Connect(bool respectFailureBackoff)
    {
        if (IsEstablished)
        {
            return Task.CompletedTask;
        }

        return SynchronizationContext.Current is not null || TaskScheduler.Current != TaskScheduler.Default
            ? Task.Run(() => ConnectUnderLock(respectFailureBackoff))
            : ConnectUnderLock(respectFailureBackoff);
    }

    async Task ConnectUnderLock(bool respectFailureBackoff)
    {
        if (IsEstablished)
        {
            return;
        }

        if (respectFailureBackoff)
        {
            ThrowIfWithinConnectFailureBackoff();
        }

        var connectTimeout = TimeSpan.FromSeconds(_connectTimeout);
        var gate = _connectGate;
        if (!await gate.Semaphore.WaitAsync(connectTimeout, _cancellationToken))
        {
            RecordConnectFailure();
            _logger.WaitingForConnectAttemptTimedOut(DescribeAttempt(), _connectTimeout);
            AbandonConnectAttemptIfStuck();
            throw new ConnectionTimedOut(DescribeCurrentEndpoint(), _connectTimeout);
        }

        try
        {
            if (IsEstablished)
            {
                return;
            }

            // The attempt we queued behind may have just failed. Paying for our own full attempt on top of the
            // wait we already served is what turned one unreachable kernel into a thread per caller.
            if (respectFailureBackoff)
            {
                ThrowIfWithinConnectFailureBackoff();
            }

            // Handed the lock but only run after it was retired as stuck: a newer attempt owns the connection now,
            // and this caller's late wake-up says nothing about it, so it does not start the failure back-off either.
            if (!gate.TryStartAttempt(_timeProvider))
            {
                throw new ConnectionTimedOut(DescribeCurrentEndpoint(), _connectTimeout);
            }

            await ConnectInternal(gate);
            _lastConnectFailure = null;
        }
        catch when (!gate.IsRetired)
        {
            RecordConnectFailure();
            throw;
        }
        finally
        {
            gate.FinishAttempt();

            // A retired attempt's phase is not the current attempt's to reset.
            if (!gate.IsRetired)
            {
                _attemptPhase = "idle";
            }

            gate.Semaphore.Release();
        }
    }

    /// <summary>
    /// Abandons the connect attempt in progress when it has held the connect lock for longer than any step of it is allowed to take.
    /// </summary>
    /// <remarks>
    /// Every step of an attempt is bounded, so an attempt past that bound is hung on something that will not come back.
    /// Left alone it starves every later attempt, including the watchdog's, for as long as the process lives. The lock
    /// is replaced rather than waited for, so the next attempt starts clean; the hung attempt keeps its old lock and
    /// whatever it was waiting on, and its channel is torn down so it fails if it ever wakes up.
    /// A lock held by a caller that never started its attempt - one that was handed the lock but never got to run - is
    /// replaced after twice the connect timeout: no connected handlers can be running without an attempt (#6550).
    /// </remarks>
    void AbandonConnectAttemptIfStuck()
    {
        var stuck = _connectGate;
        var elapsed = stuck.RetireIfStuck(
            _timeProvider,
            TimeSpan.FromSeconds(_connectTimeout * 2) + ConnectedHandlersTimeout,
            TimeSpan.FromSeconds(_connectTimeout * 2));
        if (elapsed is null)
        {
            return;
        }

        // Only the caller that retired the generation gets here. The replacement is published and the old attempt
        // detached under one lock, so a new attempt never opens its channel into the old attempt's transport, and a
        // retired gate is never left in place to refuse every later attempt.
        var description = DescribeAttempt();
        (GrpcChannel? Channel, IDisposable? Subscription) transport;
        lock (_attemptGate)
        {
            Interlocked.CompareExchange(ref _connectGate, new ConnectGate(), stuck);
            _attemptPhase = "idle";
            _runningConnectedHandlers = false;
            _lastConnectFailure = null;
            transport = DetachCurrentAttempt();
        }

        _logger.AbandonedStuckConnectAttempt(description, (int)elapsed.Value.TotalSeconds);
        DisposeTransport(transport);
    }

    /// <summary>
    /// Runs the connected handlers without letting them hold the connect lock for longer than <see cref="ConnectedHandlersTimeout"/>.
    /// </summary>
    /// <returns>Awaitable task. It faults when a handler failed within the time allowed.</returns>
    async Task RunConnectedHandlers()
    {
        _attemptPhase = "running connected handlers";
        _runningConnectedHandlers = true;
        try
        {
            var handlers = ExecutionContextDetached.Start(() => Task.Run(Lifecycle.Connected));

            // Measured by the system clock, like the start grace period: it is a guard against a hang, not part of the
            // connect budget, and a handler is free to fail with a timeout of its own, which must reach the caller as it is.
            using var patience = new CancellationTokenSource();
            var finished = await Task.WhenAny(handlers, Task.Delay(ConnectedHandlersTimeout, TimeProvider.System, patience.Token));
            await patience.CancelAsync();
            if (ReferenceEquals(finished, handlers))
            {
                await handlers;
                return;
            }

            _logger.ConnectedHandlersStillRunning(DescribeAttempt(), (int)ConnectedHandlersTimeout.TotalSeconds);

            // They keep running and the lifecycle logs each handler's failure, so a late one is only observed here.
            _ = handlers.ContinueWith(static task => task.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }
        finally
        {
            _runningConnectedHandlers = false;
        }
    }

    /// <summary>
    /// Records that a connect attempt failed, starting the back-off window that makes subsequent callers fail fast.
    /// </summary>
    /// <remarks>
    /// Only once a connection has actually been established. A kernel that is not up yet while its client starts is
    /// ordinary - the client is expected to keep trying and come good - so the failure state deliberately does not
    /// arm before the first successful connect. What #3948 reports is the other case: a connection that worked and
    /// then stopped recovering, where every later call paid for an attempt of its own.
    /// </remarks>
    void RecordConnectFailure()
    {
        if (_hasEverConnected)
        {
            _lastConnectFailure = _timeProvider.GetUtcNow();
        }
    }

    /// <summary>
    /// Fail immediately while the back-off after a failed connect attempt is still running.
    /// </summary>
    /// <exception cref="ConnectionUnavailable">Thrown when the back-off has not elapsed.</exception>
    /// <remarks>
    /// Without this every caller pays the full connect timeout on its own thread for as long as the kernel stays
    /// unreachable. The window is the connect timeout, so at most one attempt per timeout probes the kernel while
    /// the watchdog keeps reconnecting in the background - and a caller learns the connection is down at once
    /// rather than by waiting for it.
    /// </remarks>
    void ThrowIfWithinConnectFailureBackoff()
    {
        var lastFailure = _lastConnectFailure;
        if (lastFailure is not null && _timeProvider.GetUtcNow() - lastFailure.Value < TimeSpan.FromSeconds(_connectTimeout))
        {
            throw new ConnectionUnavailable(_connectionString);
        }
    }

    void HandleConnectTimedOut(string candidates)
    {
        if (_hasEverConnected)
        {
            _logger.TimedOut(candidates, _connectTimeout);
            throw new ConnectionTimedOut(candidates, _connectTimeout);
        }

        _logger.NotAcceptingConnectionsYet(candidates, _connectTimeout);
    }

    async Task ConnectInternal(ConnectGate gate)
    {
        _logger.Connecting(_connectionString.Redacted);
        _attemptEndpoint = null;
        _attemptPhase = "resolving servers";
        DisposeCurrentAttempt(gate);

        var untried = await ResolveCandidates();
        var candidates = untried.Count == 0 ? _connectionString.Redacted : string.Join(", ", untried.Select(DescribeEndpoint));
        var connected = untried.Count > 0 && await TryConnectToAnyCandidate(untried, gate);

        if (_skipKeepAlive)
        {
            // Nothing keeps retrying without the watchdog, so a connect that reached no endpoint has to fail its
            // caller; returning normally would report success with no services and no connected lifecycle (#3948).
            if (!connected)
            {
                throw new ConnectionTimedOut(candidates, _connectTimeout);
            }

            return;
        }

        await StartMonitoring();

        if (!connected)
        {
            // Returning normally here reported success while the lifecycle stayed disconnected, so there was no
            // failure state to observe and no back-off to apply - the next call simply re-entered and paid the
            // timeout again (#3948). The watchdog keeps reconnecting in the background.
            //
            // Only once a connection has been established, though. A kernel that has not come up yet while its
            // client starts is ordinary, and a host that cannot boot through it is worse than one that keeps
            // trying - so the first connect keeps waiting on the watchdog rather than failing its caller.
            HandleConnectTimedOut(candidates);
        }
    }

    /// <summary>
    /// Resolves the servers to try for this attempt.
    /// </summary>
    /// <returns>The servers, or none when they could not be resolved and the watchdog will try again.</returns>
    /// <remarks>
    /// Resolving is done afresh for every attempt, so a replaced server is found once its records are. While none are
    /// published - every pod of a rollout not yet ready, for a <c language="text">chronicle+srv</c> connection string - the kernel is as
    /// unreachable as one that does not answer, and is treated the same way: the attempt fails, and the watchdog keeps
    /// resolving in the background instead of the failure taking the host down on its first connect. Without the
    /// watchdog nothing would try again, so the failure is surfaced as it is.
    /// <para>
    /// A misspelled name looks exactly like one whose records are not published yet. So once resolving has failed
    /// <see cref="ResolutionFailuresBeforeError"/> times in a row, that is logged as an error, making a lasting
    /// configuration error visible as one rather than as one more warning.
    /// </para>
    /// </remarks>
    async Task<List<ChronicleServerAddress>> ResolveCandidates()
    {
        try
        {
            List<ChronicleServerAddress> candidates = [.. await BoundByConnectTimeout(() => _serverAddressResolver.Resolve(_connectionString))];
            Interlocked.Exchange(ref _consecutiveResolutionFailures, 0);
            return candidates;
        }
        catch (Exception ex) when (!_skipKeepAlive && ex is NoSrvRecordsFound or DnsResponseException or SocketException or ConnectionTimedOut)
        {
            var failures = Interlocked.Increment(ref _consecutiveResolutionFailures);
            if (failures == ResolutionFailuresBeforeError)
            {
                _logger.StillCouldNotResolveServers(_connectionString.Redacted, failures, ex.Message);
            }
            else
            {
                _logger.CouldNotResolveServers(_connectionString.Redacted, ex.Message);
            }

            return [];
        }
    }

    /// <summary>
    /// Tries the untried servers in turn until one completes its handshake or the connect budget is spent.
    /// </summary>
    /// <param name="untried">The servers not yet tried. Picked ones are removed.</param>
    /// <param name="gate">The connect lock held by this attempt.</param>
    /// <returns>True if a server completed its handshake.</returns>
    async Task<bool> TryConnectToAnyCandidate(List<ChronicleServerAddress> untried, ConnectGate gate)
    {
        var budget = TimeSpan.FromSeconds(_connectTimeout);
        var started = _timeProvider.GetUtcNow();

        // A single endpoint that never answers must not take the whole budget while another one is up, so each
        // endpoint but the last gets a bounded handshake: at most EndpointHandshakeTimeout, and at most its even share
        // of what remains, so the bound holds even when it is as long as the connect timeout itself (#6860). The last
        // one gets whatever remains, which for a single address is the full connect timeout - exactly what it always was.
        //
        // An even share can be too short for a server that is up but slow to answer. So after an attempt in which no
        // server answered, the attempt is led by a server that has not led such an attempt yet, and the leader gets up
        // to the whole EndpointHandshakeTimeout; the others share what remains. Once every server has led, the rotation
        // starts over. With N servers, every server therefore leads within N attempts that reach no server, so a slow
        // server cannot be starved by servers that fail fast or hang ahead of it.
        var leaders = StartProbingIfNoServerAnswered(untried);
        ChronicleServerAddress? firstFailed = null;
        while (true)
        {
            var leading = leaders is not null && untried.Count > 1;
            var address = await TakeNextCandidate(untried, leading ? leaders : null);
            if (leading)
            {
                RecordProbeLeader(address, gate);
                leaders = null;
            }

            var remaining = budget - (_timeProvider.GetUtcNow() - started);
            var attemptBudget = untried.Count == 0
                ? remaining
                : BoundedHandshakeBudget(remaining, leading ? 1 : untried.Count + 1);

            try
            {
                if (await TryConnectTo(address, attemptBudget, gate))
                {
                    ForgetFailedAttempts();
                    return true;
                }
            }
            catch (ObjectDisposedException) when (WasSuperseded(gate))
            {
                // The replacement disposed this attempt's channel before the attempt saw it was replaced, so gRPC
                // reported the disposal first. Report the replacement as a timeout, which the watchdog retries.
                throw AttemptEnded();
            }

            firstFailed ??= address;
            if (untried.Count == 0 || _timeProvider.GetUtcNow() - started >= budget)
            {
                LeaveForLastNextTime(firstFailed, gate);
                return false;
            }

            DisposeCurrentAttempt(gate);
        }
    }

    /// <summary>
    /// Gets the servers that may lead this attempt when the previous attempt reached no server.
    /// </summary>
    /// <param name="candidates">The servers this attempt may try.</param>
    /// <returns>The servers that have not led an attempt yet, or null when the previous attempt reached a server.</returns>
    List<ChronicleServerAddress>? StartProbingIfNoServerAnswered(List<ChronicleServerAddress> candidates)
    {
        lock (_attemptGate)
        {
            if (!_lastAttemptReachedNoServer || candidates.Count == 0)
            {
                return null;
            }

            var notLed = candidates.Where(address => !_ledProbe.Contains(address)).ToList();
            if (notLed.Count == 0)
            {
                // Every server has led once: start the rotation over.
                _ledProbe.Clear();
                notLed = [.. candidates];
            }

            return notLed;
        }
    }

    void RecordProbeLeader(ChronicleServerAddress address, ConnectGate gate)
    {
        lock (_attemptGate)
        {
            // A replaced or stopping attempt records nothing, so a selection that returns after a newer attempt
            // connected cannot take a server's turn to lead.
            if (_stopping || !ReferenceEquals(gate, _connectGate))
            {
                return;
            }

            _ledProbe.Add(address);
        }
    }

    void ForgetFailedAttempts()
    {
        lock (_attemptGate)
        {
            _lastAttemptReachedNoServer = false;
            _ledProbe.Clear();
        }
    }

    TimeSpan BoundedHandshakeBudget(TimeSpan remaining, int candidatesLeft)
    {
        var share = remaining.Ticks > 0 ? remaining.Ticks / candidatesLeft : 0;
        return TimeSpan.FromTicks(Math.Min(EndpointHandshakeTimeout.Ticks, share));
    }

    /// <summary>
    /// Leaves the server that failed first in an attempt where no server answered for last in the next attempt.
    /// </summary>
    /// <param name="address">The server that failed first.</param>
    /// <param name="gate">The connect lock generation of the attempt.</param>
    /// <remarks>
    /// Without this, the server left for last stays the one whose session ended last. When that is the server that
    /// is still up - it reset the session - and the other server is down, every attempt led with the server that is
    /// down, and a client could wait minutes for it to come back while the survivor was reachable (#6860).
    /// <para>
    /// An attempt that was replaced or is stopping records nothing, so a late failure of a retired attempt cannot
    /// override the order a newer attempt or a newer drop chose.
    /// </para>
    /// </remarks>
    void LeaveForLastNextTime(ChronicleServerAddress address, ConnectGate gate)
    {
        lock (_attemptGate)
        {
            if (_stopping || !ReferenceEquals(gate, _connectGate))
            {
                return;
            }

            _lastDroppedAddress = address;
            _lastAttemptReachedNoServer = true;
        }
    }

    async Task StartMonitoring()
    {
        // Re-arm the staleness clock right before the watchdog starts evaluating it. The clock was last set
        // when the keep-alive stream was subscribed - potentially a full connect timeout ago if the wait timed
        // out. Starting the watchdog on that stale a timestamp let it declare the session dropped on its very
        // first tick, against a connection that never finished establishing (or, on a kernel slow to answer
        // during its own restart, one still legitimately coming up) - tearing the channel down and immediately
        // reconnecting on top of an attempt that might still have succeeded.
        _watchDog.NotifyKeepAlive();
        await ExecutionContextDetached.Start(() => Task.Run(_watchDog.Start));
    }

    void DisposeCurrentAttempt(ConnectGate? gate = null, bool stopping = false, bool shutdownChannel = false)
    {
        (GrpcChannel? Channel, IDisposable? Subscription) transport;
        lock (_attemptGate)
        {
            if (gate is not null && !ReferenceEquals(gate, _connectGate))
            {
                return;
            }

            if (stopping)
            {
                _stopping = true;
                _establishedKeepAliveAddress = null;
                _connectTcs?.TrySetCanceled();
            }

            transport = DetachCurrentAttempt();
        }

        DisposeTransport(transport, shutdownChannel);
    }

    /// <summary>
    /// Detaches the current transport under the caller's attempt gate so disposal can happen outside the gate.
    /// </summary>
    /// <returns>The resources to dispose.</returns>
    (GrpcChannel? Channel, IDisposable? Subscription) DetachCurrentAttempt()
    {
        RetireKeepAlive();
        _servicesMatchCurrentChannel = false;
        _ = _compatibilityRepeatCancellation?.CancelAsync();
        _compatibilityRepeatCancellation = null;
        var transport = (_channel, _keepAliveSubscription);
        _channel = null;
        _keepAliveSubscription = null;
        return transport;
    }

    GrpcChannel OpenAttemptChannel(ChronicleServerAddress address, ConnectGate gate)
    {
        var channel = CreateGrpcChannel(address);
        lock (_attemptGate)
        {
            if (!_stopping && ReferenceEquals(gate, _connectGate))
            {
                _channel = channel;
                return channel;
            }
        }

        channel.Dispose();
        throw AttemptEnded();
    }

    /// <summary>
    /// Checks that an attempt still owns the connection. Call under <see cref="_attemptGate"/>.
    /// </summary>
    /// <param name="gate">The connect lock generation of the attempt.</param>
    /// <param name="channel">The channel the attempt opened.</param>
    /// <returns>True if the connection is not stopping, the attempt was not replaced and its channel is still current.</returns>
    bool OwnsAttempt(ConnectGate gate, GrpcChannel channel) =>
        !_stopping && ReferenceEquals(gate, _connectGate) && ReferenceEquals(_channel, channel);

    /// <summary>
    /// Checks whether an attempt's connect lock generation was replaced while the connection keeps running.
    /// </summary>
    /// <param name="gate">The connect lock generation of the attempt.</param>
    /// <returns>True if the attempt was replaced rather than ended by stopping or cancellation.</returns>
    bool WasSuperseded(ConnectGate gate)
    {
        lock (_attemptGate)
        {
            return !_stopping && !_cancellationToken.IsCancellationRequested && !ReferenceEquals(gate, _connectGate);
        }
    }

    /// <summary>
    /// Creates the failure for an attempt that no longer owns the connection.
    /// </summary>
    /// <returns>The exception to throw.</returns>
    /// <remarks>
    /// Only stopping ends the caller: disposal or cancellation is what the watchdog exits on. An attempt that was
    /// replaced reports a timeout, which the watchdog retries; otherwise a watchdog running a retired attempt would
    /// stop, and if the replacement found it still running, later drops would go unmonitored.
    /// </remarks>
    Exception AttemptEnded()
    {
        if (_cancellationToken.IsCancellationRequested)
        {
            return new OperationCanceledException(_cancellationToken);
        }

        return _stopping
            ? new ObjectDisposedException(nameof(ChronicleConnection))
            : new ConnectionTimedOut(DescribeCurrentEndpoint(), _connectTimeout);
    }

    async Task AskForCompatibility(IConnectionService connectionService, Func<bool>? isCurrent, Action<RpcException> unanswered, CancellationToken abandoned = default)
    {
        CompatibilityResponse response;

        try
        {
            response = await connectionService.CheckCompatibility(new()
            {
                ClientType = ChronicleClientIdentity.Type,
                ClientVersion = ChronicleClientIdentity.Version,
                ProtocolVersion = ChronicleClientIdentity.ProtocolVersion,
                DescriptorSet = WireContractDescriptorSet.Bytes.ToArray()
            });
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.Unimplemented)
        {
            // A server from before the check moved server-side does not have this method. Fall back to the older
            // exchange it does have, so upgrading the client does not silently drop the check against those servers.
            // Such a server predates the capabilities handshake, so it is known to advertise no capabilities.
            abandoned.ThrowIfCancellationRequested();
            await CheckCompatibilityAgainstOlderServer(connectionService, abandoned);
            PublishCompatibility(new([], true, null), isCurrent);
            return;
        }
        catch (RpcException ex)
        {
            unanswered(ex);
            return;
        }

        // An answer nobody waits for is dropped: a later repeat asks again and reports what it gets.
        abandoned.ThrowIfCancellationRequested();

        if (!response.IsCompatible)
        {
            var message = IncompatibilityMessage.Build(
                DescribeCurrentEndpoint(),
                response.ServerVersion,
                response.ServerProtocolVersion,
                response.Incompatibilities);

            _logger.IncompatibleWithServer(message);
            throw new IncompatibleServerException(message);
        }

        var serverVersion = Version.TryParse(response.ServerVersion, out var version) ? version : null;
        PublishCompatibility(new(response.Capabilities.ToImmutableArray(), true, serverVersion), isCurrent);
        _logger.CompatibilityCheckPassed(ChronicleClientIdentity.Version, ChronicleClientIdentity.ProtocolVersion, response.ServerVersion, response.ServerProtocolVersion);
    }

    /// <summary>
    /// Runs the connect-time compatibility check, recording the answer only while the asking attempt owns the connection.
    /// </summary>
    /// <param name="connectionService">The connection service to ask.</param>
    /// <param name="isCurrent">Whether the asking attempt still owns the connection, or null to always record. Called under <see cref="_attemptGate"/>.</param>
    /// <returns>Awaitable task.</returns>
    Task CheckCompatibilityFor(IConnectionService connectionService, Func<bool>? isCurrent)
    {
        PublishCompatibility(_unknownCompatibility, isCurrent);
        return AskForCompatibility(connectionService, isCurrent, ReportUnansweredCompatibilityCheck);
    }

    void ReportUnansweredCompatibilityCheck(RpcException error)
    {
        if (error.StatusCode == StatusCode.Unavailable)
        {
            // The connect attempt's own outcome (warning, error or connected) reports the transport state.
            _logger.CompatibilityCheckUnreachable(error.GetType().Name);
            return;
        }

        // Not being able to ask says nothing about whether the two sides agree, so the connection is used and the
        // question is repeated once it is established.
        _logger.FailedToCheckCompatibility(error.GetType().Name);
    }

    void PublishCompatibility(CompatibilityState state, Func<bool>? isCurrent)
    {
        lock (_attemptGate)
        {
            if (isCurrent is not null && !isCurrent())
            {
                return;
            }

            _compatibility = state;
        }
    }

    /// <summary>
    /// Keeps asking an established connection's kernel for what the check during connect did not get an answer to.
    /// </summary>
    /// <param name="address">The server connected to.</param>
    /// <param name="gate">The connect lock generation of the attempt.</param>
    /// <param name="channel">The channel the attempt opened.</param>
    /// <param name="callInvoker">The call invoker of the channel.</param>
    /// <param name="clientFactory">The client factory of the channel.</param>
    void RepeatUnansweredCompatibilityCheck(ChronicleServerAddress address, ConnectGate gate, GrpcChannel channel, CallInvoker callInvoker, InProcessAwareGrpcClientProxiesClientFactory clientFactory)
    {
        if (_skipCompatibilityCheck)
        {
            return;
        }

        CancellationTokenSource cancellation;
        lock (_attemptGate)
        {
            if (!OwnsAttempt(gate, channel) || _compatibility.CapabilitiesAreKnown)
            {
                return;
            }

            cancellation = CancellationTokenSource.CreateLinkedTokenSource(_cancellationToken);
            _compatibilityRepeatCancellation = cancellation;
        }

        CompatibilityCheckRepeat = ExecutionContextDetached.Start(() => RepeatCompatibilityCheck(
            abandoned => CreateConnectionService(address, BoundRepeatedCalls(callInvoker, abandoned), clientFactory),
            () => OwnsAttempt(gate, channel),
            cancellation));
    }

    async Task RepeatCompatibilityCheck(Func<CancellationToken, IConnectionService> connectionServiceFor, Func<bool> isCurrent, CancellationTokenSource cancellation)
    {
        var token = cancellation.Token;
        var delay = _firstCompatibilityRepeatDelay;
        try
        {
            while (!token.IsCancellationRequested)
            {
                await Task.Delay(delay, _timeProvider, token).ConfigureAwait(false);
                if (!isCurrent())
                {
                    return;
                }

                try
                {
                    await AskAgainForCompatibility(connectionServiceFor, isCurrent, token).ConfigureAwait(false);
                }
                catch (IncompatibleServerException)
                {
                    // Already logged. The session is kept with the capabilities unknown; the next connect decides.
                    return;
                }
                catch (Exception ex)
                {
                    _logger.CompatibilityCheckStillUnanswered(ex.GetType().Name);
                }

                if (_compatibility.CapabilitiesAreKnown)
                {
                    return;
                }

                delay = TimeSpan.FromTicks(Math.Min(delay.Ticks * 2, _longestCompatibilityRepeatDelay.Ticks));
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // The connection was replaced, stopped or disposed.
        }
        finally
        {
            lock (_attemptGate)
            {
                if (ReferenceEquals(_compatibilityRepeatCancellation, cancellation))
                {
                    _compatibilityRepeatCancellation = null;
                }
            }

            cancellation.Dispose();
        }
    }

    async Task AskAgainForCompatibility(Func<CancellationToken, IConnectionService> connectionServiceFor, Func<bool> isCurrent, CancellationToken session)
    {
        // The expiry runs before the call is made, so the time it takes to start the call counts against it.
        using var expiry = new CancellationTokenSource(_compatibilityRepeatCallDeadline, _timeProvider);
        using var abandoned = CancellationTokenSource.CreateLinkedTokenSource(session, expiry.Token);

        // Checked where the answer is recorded, so nothing is published once the call is abandoned or the repeat
        // cancelled - not even by the older-server fallback, which records an answer after a call that failed.
        var cancelled = abandoned.Token;

        // Started on another thread, as during connect: a token provider can block before it returns a task.
        var call = Task.Run(
            () => AskForCompatibility(
                connectionServiceFor(cancelled),
                () => !cancelled.IsCancellationRequested && isCurrent(),
                error => _logger.CompatibilityCheckStillUnanswered(error.GetType().Name),
                cancelled),
            cancelled);

        // An abandoned call can still fail later; observe that so it does not surface as an unobserved exception.
        _ = call.ContinueWith(
            static done => _ = done.Exception,
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
        await call.WaitAsync(abandoned.Token).ConfigureAwait(false);
    }

    /// <summary>
    /// Picks the next server to try, asking the load balancer among those not yet tried in this connect.
    /// </summary>
    /// <param name="untried">The servers not yet tried. The picked one is removed.</param>
    /// <param name="onlyFrom">Optionally the servers to pick from, when any of them is still untried.</param>
    /// <returns>The server to try.</returns>
    /// <remarks>
    /// The server whose session just ended is left for last while others remain - it is the one most likely to be
    /// restarting, and a node that has just come back reports no connections, which the least-connections
    /// strategy would otherwise prefer.
    /// </remarks>
    async Task<ChronicleServerAddress> TakeNextCandidate(List<ChronicleServerAddress> untried, List<ChronicleServerAddress>? onlyFrom = null)
    {
        var pool = onlyFrom?.Where(untried.Contains).ToList() is { Count: > 0 } restricted ? restricted : untried;
        if (pool.Count > 1 && _lastDroppedAddress is not null)
        {
            var others = pool.Where(address => address != _lastDroppedAddress).ToList();
            if (others.Count > 0)
            {
                pool = others;
            }
        }

        _attemptPhase = "selecting a server";
        var next = await BoundByConnectTimeout(() => _loadBalancerStrategy.Next(pool));
        if (!untried.Remove(next))
        {
            untried.Clear();
        }

        return next;
    }

    /// <summary>
    /// Tries to establish the connection against one server.
    /// </summary>
    /// <param name="address">The server to connect to.</param>
    /// <param name="budget">How long to wait for the server to complete its handshake.</param>
    /// <param name="gate">The connect lock held by this attempt.</param>
    /// <returns>True if the connection was established, false if the handshake failed or ran out of time.</returns>
    async Task<bool> TryConnectTo(ChronicleServerAddress address, TimeSpan budget, ConnectGate gate)
    {
        var attemptStarted = _timeProvider.GetTimestamp();
        _currentServerAddress = address;
        _attemptEndpoint = DescribeEndpoint(address);
        _attemptPhase = "acquiring the access token";
        _logger.AttemptingEndpoint(_attemptEndpoint);

        if (!await TokenProviderAnswers(address, budget))
        {
            return false;
        }

        _attemptPhase = "creating the channel";
        var channel = OpenAttemptChannel(address, gate);
        var clientFactory = new InProcessAwareGrpcClientProxiesClientFactory();
        var callInvoker = channel
            .Intercept(new AuthenticationClientInterceptor(_tokenProvider, _loggerFactory.CreateLogger<AuthenticationClientInterceptor>(), TimeSpan.FromSeconds(_connectTimeout)))
            .Intercept(new CorrelationIdClientInterceptor(_correlationIdAccessor))
            .Intercept(new CallDeadlineInterceptor(DefaultCallDeadline, TimeProvider.System));

        // Perform compatibility check before establishing connection
        if (!_skipCompatibilityCheck)
        {
            try
            {
                _attemptPhase = "checking compatibility";
                var compatibilityBudget = budget - _timeProvider.GetElapsedTime(attemptStarted);

                // Include call creation in the endpoint budget, not just the time waiting for a response.
                var check = Task.Run(() => CheckCompatibilityFor(CreateConnectionService(address, callInvoker, clientFactory), () => OwnsAttempt(gate, channel)));
                await AllowToStart(check);
                await check.WaitAsync(compatibilityBudget > TimeSpan.Zero ? compatibilityBudget : TimeSpan.Zero, _timeProvider);
            }
            catch (TimeoutException)
            {
                _logger.EndpointHandshakeFailed(DescribeEndpoint(address), "the compatibility check timed out");
                return false;
            }
        }

        // Published only while the attempt still owns the connection: a replaced attempt must not swap a healthy
        // replacement's services for proxies on its own, disposed channel - with keep-alive skipped nothing checks later.
        var services = CreateServices(callInvoker, clientFactory);
        lock (_attemptGate)
        {
            if (!OwnsAttempt(gate, channel))
            {
                throw AttemptEnded();
            }

            _services = services;
            _servicesMatchCurrentChannel = true;
        }

        if (_skipKeepAlive)
        {
            _logger.Connected();
            _hasEverConnected = true;
            RepeatUnansweredCompatibilityCheck(address, gate, channel, callInvoker, clientFactory);
            await RunConnectedHandlers();
            return true;
        }

        // Token acquisition, the compatibility check and the handshake share the endpoint budget.
        var remaining = budget - _timeProvider.GetElapsedTime(attemptStarted);
        return await AwaitHandshake(address, gate, channel, callInvoker, clientFactory, remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero);
    }

    /// <summary>
    /// Checks that the token provider answers before opening the channel, even when keep-alive is skipped.
    /// </summary>
    /// <param name="address">The server being connected to.</param>
    /// <param name="budget">How long to wait for the token provider.</param>
    /// <returns>True if the provider answered successfully within the budget.</returns>
    async Task<bool> TokenProviderAnswers(ChronicleServerAddress address, TimeSpan budget)
    {
        if (_tokenProvider is NoOpTokenProvider)
        {
            // Nothing to fetch, and nothing that could block.
            return true;
        }

        try
        {
            // A provider may block synchronously before it returns its task. Ask it from the thread pool so the endpoint
            // budget bounds that too, and the connect lock is never held by a provider that does not answer.
            await TokenRequests.WaitWithin(
                token => Task.Run(() => _tokenProvider.GetAccessToken(token), token),
                budget,
                _timeProvider,
                _cancellationToken,
                AllowToStart);
            return true;
        }
        catch (Exception ex) when (!_cancellationToken.IsCancellationRequested)
        {
            var reason = ex is TimeoutException
                ? "the token provider did not answer in time"
                : $"the token provider failed ({TokenDiagnostics.Label(TokenDiagnostics.Categorize(ex))})";
            _logger.EndpointHandshakeFailed(DescribeEndpoint(address), reason);
            return false;
        }
    }

    IConnectionService CreateConnectionService(ChronicleServerAddress address, CallInvoker callInvoker, InProcessAwareGrpcClientProxiesClientFactory clientFactory) =>
        ConnectionServiceFactory?.Invoke(address, callInvoker) ?? callInvoker.CreateGrpcService<IConnectionService>(clientFactory);

    Services CreateServices(CallInvoker callInvoker, InProcessAwareGrpcClientProxiesClientFactory clientFactory) =>
        ChooseObservation(
            CreatePerObserverServices(callInvoker, clientFactory),
            MultiplexObservation,
            Capabilities,
            () => new Multiplexed.GrpcMultiplexedObservationTransport(callInvoker, clientFactory.Configuration),
            _loggerFactory,
            _cancellationToken);

    Services CreatePerObserverServices(CallInvoker callInvoker, InProcessAwareGrpcClientProxiesClientFactory clientFactory)
    {
        return new Services(
            callInvoker.CreateGrpcService<ICompliance>(clientFactory),
            callInvoker.CreateGrpcService<IEventStores>(clientFactory),
            callInvoker.CreateGrpcService<INamespaces>(clientFactory),
            callInvoker.CreateGrpcService<IRecommendations>(clientFactory),
            callInvoker.CreateGrpcService<Contracts.Patterns.IPatterns>(clientFactory),
            callInvoker.CreateGrpcService<IIdentities>(clientFactory),
            callInvoker.CreateGrpcService<Contracts.Sequences.IEventSequences>(clientFactory),
            callInvoker.CreateGrpcService<IEventTypes>(clientFactory),
            callInvoker.CreateGrpcService<IConstraints>(clientFactory),
            callInvoker.CreateGrpcService<IObservers>(clientFactory),
            callInvoker.CreateGrpcService<IFailedPartitions>(clientFactory),
            callInvoker.CreateGrpcService<IReactors>(clientFactory),
            callInvoker.CreateGrpcService<IReducers>(clientFactory),
            callInvoker.CreateGrpcService<IProjections>(clientFactory),
            callInvoker.CreateGrpcService<IWebhooks>(clientFactory),
            callInvoker.CreateGrpcService<IExternalServices>(clientFactory),
            callInvoker.CreateGrpcService<ICaptures>(clientFactory),
            callInvoker.CreateGrpcService<IEventStoreSubscriptions>(clientFactory),
            callInvoker.CreateGrpcService<Contracts.ReadModels.IReadModels>(clientFactory),
            callInvoker.CreateGrpcService<Contracts.ReadModels.IMaterializedReadModels>(clientFactory),
            callInvoker.CreateGrpcService<Contracts.ReadModelExplorer.IReadModelExplorer>(clientFactory),
            callInvoker.CreateGrpcService<IJobs>(clientFactory),
            callInvoker.CreateGrpcService<IEventSeeding>(clientFactory),
            callInvoker.CreateGrpcService<IUsers>(clientFactory),
            callInvoker.CreateGrpcService<IApplications>(clientFactory),
            callInvoker.CreateGrpcService<IServer>(clientFactory),
            callInvoker.CreateGrpcService<IConnectionService>(clientFactory),
            callInvoker.CreateGrpcService<IEventSources>(clientFactory))
        {
            Administrators = callInvoker.CreateGrpcService<Contracts.Security.IAdministrators>(clientFactory),
            ConstraintIndexes = callInvoker.CreateGrpcService<Contracts.Events.Constraints.Operator.IConstraintIndexes>(clientFactory),
            Occurrences = callInvoker.CreateGrpcService<Contracts.Occurrences.IOccurrences>(clientFactory),
            Imports = callInvoker.CreateGrpcService<Contracts.Imports.IImports>(clientFactory),
            Branches = callInvoker.CreateGrpcService<Contracts.Branches.IBranches>(clientFactory),
            Secrets = callInvoker.CreateGrpcService<Contracts.Secrets.ISecrets>(clientFactory),
            Federation = callInvoker.CreateGrpcService<Contracts.Federation.IFederation>(clientFactory),
            EventStoreSubscriptionContributions = callInvoker.CreateGrpcService<Contracts.Observation.EventStoreSubscriptions.IEventStoreSubscriptionContributions>(clientFactory)
        };
    }

    async Task<bool> AwaitHandshake(ChronicleServerAddress address, ConnectGate gate, GrpcChannel channel, CallInvoker callInvoker, InProcessAwareGrpcClientProxiesClientFactory clientFactory, TimeSpan budget)
    {
        _attemptPhase = "awaiting the handshake";
        var service = CreateConnectionService(address, callInvoker, clientFactory);
        var handshake = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_attemptGate)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            if (!OwnsAttempt(gate, channel))
            {
                throw AttemptEnded();
            }

            _connectTcs = handshake;

            // A replaced attempt's outstanding answer must not hold back this attempt's answers.
            _keepAliveAnswer = null;
            _watchDog.NotifyKeepAlive();
        }

        var connectionId = Lifecycle.ConnectionId;
        var subscribing = ExecutionContextDetached.Start(() => Task.Run(() => SubscribeToKeepAlive(handshake, address, service, service.Connect(
            new()
            {
                ConnectionId = connectionId,
                ClientVersion = ClientProcess.Version,
                IsRunningWithDebugger = Debugger.IsAttached,
                ProcessId = ClientProcess.Id,
                ProcessPath = ClientProcess.Path,
                MachineName = ClientProcess.MachineName,
                ClientType = ChronicleClientIdentity.Type,
            }))));

        try
        {
            // Opening the stream and receiving its first keep-alive share the remaining endpoint budget.
            await AllowToStart(subscribing);
            await Task.WhenAll(subscribing, handshake.Task).WaitAsync(budget, _timeProvider);
        }
        catch (Exception ex) when (ex is TimeoutException or ConnectionUnavailable or RpcException)
        {
            var owned = RetireFailedHandshake(handshake, gate, channel);
            _logger.EndpointHandshakeFailed(DescribeEndpoint(address), ex is RpcException rpc ? rpc.StatusCode.ToString() : ex.Message);
            if (owned)
            {
                RefreshTokenAfterRefusal(address, ex);
            }

            return false;
        }

        _logger.Connected();
        _hasEverConnected = true;
        RepeatUnansweredCompatibilityCheck(address, gate, channel, callInvoker, clientFactory);
        try
        {
            await RunConnectedHandlers();
        }
        catch
        {
            if (!_cancellationToken.IsCancellationRequested)
            {
                try
                {
                    await StartMonitoring();
                }
                catch
                {
                    // Monitor startup must not replace the connected handler's original failure.
                }
            }
            throw;
        }
        return true;
    }

    /// <summary>
    /// Retires a failed handshake and leaves a fresh connection identifier for the next one, if the attempt still owns the connection.
    /// </summary>
    /// <param name="handshake">The handshake that failed.</param>
    /// <param name="gate">The connect lock generation of the attempt.</param>
    /// <param name="channel">The channel the attempt opened.</param>
    /// <returns>True if the attempt still owned the connection; false if it was replaced or the connection is stopping.</returns>
    /// <remarks>
    /// A kernel can keep the identifier of a connection whose handshake never completed, and refuse it on the next
    /// attempt as belonging to someone else; a new identifier cannot collide with it (#6550). The ownership check and
    /// the renewal are one step under the attempt gate: an attempt that resumes after it was replaced would otherwise
    /// renew the identifier the replacement has already sent, and everything registered afterwards would carry an
    /// identifier the kernel never saw.
    /// </remarks>
    bool RetireFailedHandshake(TaskCompletionSource handshake, ConnectGate gate, GrpcChannel channel)
    {
        lock (_attemptGate)
        {
            if (!ReferenceEquals(_connectTcs, handshake) || !OwnsAttempt(gate, channel))
            {
                return false;
            }

            RetireKeepAlive();
            if (!Lifecycle.IsConnected)
            {
                Lifecycle.RenewConnectionId();
            }

            return true;
        }
    }

    /// <summary>
    /// Refreshes the token when the kernel refused the credentials of a handshake.
    /// </summary>
    /// <param name="address">The server that did not complete the handshake.</param>
    /// <param name="error">Why it did not.</param>
    /// <remarks>
    /// A refusal of the credentials is not fixed by asking again with the same token, and the keep-alive stream is not
    /// retried by the authentication interceptor, so the token is refreshed. The refresh runs in the background, at most
    /// one at a time: the next server is tried at once rather than after a slow token endpoint has spent the connect
    /// budget, and a failed refresh is only logged - the next attempt reports whatever the kernel says then (#6550).
    /// </remarks>
    void RefreshTokenAfterRefusal(ChronicleServerAddress address, Exception error)
    {
        if (error is not RpcException { StatusCode: StatusCode.Unauthenticated or StatusCode.PermissionDenied } refused)
        {
            return;
        }

        lock (_tokenRefreshGate)
        {
            if (!_tokenRefresh.IsCompleted)
            {
                return;
            }

            _logger.RefreshingTokenAfterRefusedHandshake(DescribeEndpoint(address), refused.StatusCode.ToString());
            _tokenRefresh = ExecutionContextDetached.Start(() => Task.Run(RefreshTokenAfterRefusedHandshake));
        }
    }

    async Task RefreshTokenAfterRefusedHandshake()
    {
        try
        {
            await _tokenProvider.Refresh(_cancellationToken);
        }
        catch (Exception refreshError)
        {
            // Disposal cancels it; that is not a failure worth reporting.
            if (!_cancellationToken.IsCancellationRequested)
            {
                _logger.TokenRefreshAfterRefusedHandshakeFailed(TokenDiagnostics.Label(TokenDiagnostics.Categorize(refreshError)));
            }
        }
    }

    /// <summary>
    /// Runs the pre-server-side compatibility check against a server too old to have <c language="csharp">CheckCompatibility</c>.
    /// </summary>
    /// <param name="connectionService">The connection service to ask.</param>
    /// <param name="abandoned">Cancelled when a repeated check stopped waiting for this call. Not cancellable during connect.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="IncompatibleServerException">Thrown when the server no longer serves this client's contracts.</exception>
    async Task CheckCompatibilityAgainstOlderServer(IConnectionService connectionService, CancellationToken abandoned)
    {
        try
        {
            var serverSchema = await connectionService.GetDescriptorSet();
            abandoned.ThrowIfCancellationRequested();
            var result = CompatibilityValidator.Validate(
                CompatibilityValidator.GenerateClientSchema(),
                serverSchema.SchemaDefinition,
                _logger);

            if (!result.IsCompatible)
            {
                var message = IncompatibilityMessage.Build(
                    DescribeCurrentEndpoint(),
                    serverVersion: string.Empty,
                    serverProtocolVersion: string.Empty,
                    result.Errors);

                _logger.IncompatibleWithServer(message);
                throw new IncompatibleServerException(message);
            }

            _logger.CompatibilityCheckPassed(ChronicleClientIdentity.Version, ChronicleClientIdentity.ProtocolVersion, "unknown", "unknown");
        }
        catch (RpcException ex) when (!abandoned.CanBeCanceled || ex.StatusCode is not (StatusCode.DeadlineExceeded or StatusCode.Cancelled))
        {
            // A repeat whose call expired or was cancelled lets the failure through, so it counts as unanswered.
            _logger.FailedToRetrieveServerDescriptorSet(ex.GetType().Name);
        }
    }

    /// <summary>
    /// Describes a server for diagnostics. When the connection string's attribution is uncertain the address could
    /// really be user information, so the opaque replacement is used instead of the address.
    /// </summary>
    /// <param name="address">The server to describe.</param>
    /// <returns>The address, or the opaque replacement.</returns>
    string DescribeEndpoint(ChronicleServerAddress address) =>
        _connectionString.Redacted == ConnectionStringDiagnostics.Redacted ? ConnectionStringDiagnostics.Redacted : address.ToString();

    /// <summary>
    /// Describes the server currently in use, or the connection, for diagnostics.
    /// </summary>
    /// <returns>The safe description.</returns>
    string DescribeCurrentEndpoint() =>
        _currentServerAddress is null ? _connectionString.Redacted : DescribeEndpoint(_currentServerAddress);

    void ConnectIfNotConnected()
    {
        if (!IsEstablished)
        {
            Connect().GetAwaiter().GetResult();
            EnsureServicesMatchCurrentChannel();
        }
    }

    void EnsureServicesMatchCurrentChannel()
    {
        if (!Lifecycle.IsConnected && !_servicesMatchCurrentChannel)
        {
            throw new ConnectionTimedOut(DescribeCurrentEndpoint(), _connectTimeout);
        }
    }

    GrpcChannel CreateGrpcChannel(ChronicleServerAddress serverAddress)
    {
        X509Certificate2? certificate = null;
        try
        {
#pragma warning disable CA2000 // Certificate ownership is transferred to httpHandler.SslOptions.ClientCertificates
            // Only load a client certificate when one is configured. Without a certificate the client
            // still connects over TLS (server-authenticated) — it simply does not present a client
            // certificate for mutual TLS. This is the common case against a TLS server with no mutual-TLS.
            certificate = !string.IsNullOrEmpty(_certificatePath)
                ? CertificateLoader.LoadCertificate(_certificatePath, _certificatePassword)
                : null;
            var httpHandler = new SocketsHttpHandler
            {
                PooledConnectionIdleTimeout = Timeout.InfiniteTimeSpan,
                KeepAlivePingDelay = TimeSpan.FromSeconds(60),
                KeepAlivePingTimeout = TimeSpan.FromSeconds(30),
                EnableMultipleHttp2Connections = true
            };

            if (certificate is not null)
            {
                httpHandler.SslOptions.ClientCertificates = new X509CertificateCollection { certificate };
                _logger.UsingClientCertificate(ConnectionStringDiagnostics.Redacted);
            }
#pragma warning restore CA2000

            httpHandler.SslOptions.RemoteCertificateValidationCallback =
                CertificateLoader.CreateServerCertificateValidationCallback(_skipTlsValidation, certificate?.GetCertHashString(), _certificateAuthorities);

            // With TLS disabled the server speaks HTTP/2 without TLS (h2c); an http:// address makes the gRPC channel
            // use HTTP/2 with prior knowledge.
            var address = $"{(_connectionString.DisableTls ? Uri.UriSchemeHttp : Uri.UriSchemeHttps)}://{serverAddress.Host}:{serverAddress.Port}";

            var channel = GrpcChannel.ForAddress(
                address,
                new GrpcChannelOptions
                {
                    HttpHandler = HttpHandlerWrapper?.Invoke(httpHandler) ?? httpHandler,
                    DisposeHttpClient = true,
                    MaxReceiveMessageSize = _maxReceiveMessageSize,
                    MaxSendMessageSize = _maxSendMessageSize,
                    ServiceConfig = ChannelServiceConfig.Create()
                });

            _logger.ChannelCreated(DescribeEndpoint(serverAddress));
            return channel;
        }
        catch
        {
            certificate?.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Tells in the log when the kernel reports that it is busy, and when it stops, rather than leaving the client's
    /// users to guess from timeouts.
    /// </summary>
    /// <param name="status">The <see cref="KernelStatus"/> the keep-alive carried.</param>
    void ReportKernelStatus(KernelStatus status)
    {
        if (status == KernelStatus.Accepting)
        {
            _logger.KernelIsAccepting();
        }
        else
        {
            _logger.KernelIsBusy(status);
        }
    }

    /// <summary>
    /// Describes what the current connect attempt is doing, for diagnostics. Never drives behavior.
    /// </summary>
    /// <returns>The safe description: the endpoint being attempted, if any, and the phase.</returns>
    string DescribeAttempt() =>
        _attemptEndpoint is null
            ? $"no endpoint attempted yet, phase: {_attemptPhase}"
            : $"endpoint: {_attemptEndpoint}, phase: {_attemptPhase}";

    /// <summary>
    /// Runs an operation of the connect attempt that has no deadline of its own under the connect timeout.
    /// </summary>
    /// <typeparam name="T">The type of result.</typeparam>
    /// <param name="operation">The operation to run.</param>
    /// <returns>The result.</returns>
    /// <exception cref="ConnectionTimedOut">Thrown when it did not complete within the connect timeout.</exception>
    /// <remarks>
    /// An attempt holds the connect lock for as long as it runs, so a resolver or load balancer that never completes
    /// would starve every later attempt. An operation that has already completed costs no timer. It is abandoned, not cancelled, when it runs out of time.
    /// </remarks>
    async Task<T> BoundByConnectTimeout<T>(Func<Task<T>> operation)
    {
        try
        {
            var running = operation();
            if (running.IsCompleted)
            {
                return await running;
            }

            return await running.WaitAsync(TimeSpan.FromSeconds(_connectTimeout), _timeProvider, _cancellationToken);
        }
        catch (TimeoutException)
        {
            throw new ConnectionTimedOut(_connectionString.Redacted, _connectTimeout);
        }
    }

    void SubscribeToKeepAlive(TaskCompletionSource handshake, ChronicleServerAddress address, IConnectionService service, IObservable<ConnectionKeepAlive> stream)
    {
        var subscription = stream.Subscribe(
            keepAlive => HandleConnection(handshake, address, service, keepAlive),
            error => HandleStreamEnded(handshake, address, error),
            () => HandleStreamEnded(handshake, address, null));

        // Starting the call can outlive the attempt that began it; a replaced attempt must not keep its stream.
        lock (_attemptGate)
        {
            if (ReferenceEquals(_connectTcs, handshake))
            {
                _keepAliveSubscription = subscription;
                return;
            }
        }

        subscription.Dispose();
    }

    void HandleConnection(TaskCompletionSource handshake, ChronicleServerAddress address, IConnectionService service, ConnectionKeepAlive keepAlive)
    {
        bool statusChanged;
        lock (_attemptGate)
        {
            if (!ReferenceEquals(_connectTcs, handshake) || _keepAliveEnd != KeepAliveEnd.None)
            {
                return;
            }

            if (handshake.TrySetResult())
            {
                _establishedKeepAliveAddress = address;
            }
            else if (!handshake.Task.IsCompletedSuccessfully)
            {
                return;
            }

            _watchDog.NotifyKeepAlive();
            statusChanged = _kernelStatus != keepAlive.Status;
            _kernelStatus = keepAlive.Status;
        }

        if (statusChanged)
        {
            ReportKernelStatus(keepAlive.Status);
        }

        lock (_attemptGate)
        {
            if (!ReferenceEquals(_connectTcs, handshake) || _keepAliveAnswer is { IsCompleted: false })
            {
                return;
            }

            // Answer off the receive thread, and skip (rather than queue) if this attempt already has a pending answer.
            _keepAliveAnswer = RunKeepAliveAnswer(() => AnswerKeepAlive(handshake, service, keepAlive));
        }
    }

    async Task AnswerKeepAlive(TaskCompletionSource handshake, IConnectionService service, ConnectionKeepAlive keepAlive)
    {
        lock (_attemptGate)
        {
            if (!ReferenceEquals(_connectTcs, handshake))
            {
                return;
            }
        }

        try
        {
            // Bound the whole answer, including token acquisition and any refresh in the authentication interceptor.
            using var timeout = KeepAliveAnswerTimeout == Timeout.InfiniteTimeSpan
                ? null
                : new CancellationTokenSource(KeepAliveAnswerTimeout, _timeProvider);
            var context = new CallContext(new CallOptions(cancellationToken: timeout?.Token ?? CancellationToken.None));
            await service.ConnectionKeepAlive(keepAlive, context).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            // Nothing to do here: a kernel that misses the answers ends the stream, which is what reconnects.
            _logger.KeepAliveAnswerFailed(ex);
        }
    }

    /// <summary>
    /// Reacts to the keep-alive stream ending, whether it failed or completed.
    /// </summary>
    /// <param name="handshake">The attempt the stream belongs to.</param>
    /// <param name="address">The server the stream was opened against.</param>
    /// <param name="error">The failure, or null when the stream completed.</param>
    /// <remarks>
    /// Before the first keep-alive this fails the handshake at once so the next server is tried without waiting
    /// out the timeout. After it, the session is gone, so the watchdog is asked to reconnect now rather than
    /// after the keep-alive has gone stale.
    /// </remarks>
    void HandleStreamEnded(TaskCompletionSource handshake, ChronicleServerAddress address, Exception? error)
    {
        lock (_attemptGate)
        {
            if (!ReferenceEquals(_connectTcs, handshake) || _keepAliveEnd != KeepAliveEnd.None)
            {
                return;
            }

            if (!handshake.Task.IsCompletedSuccessfully)
            {
                handshake.TrySetException(error ?? new ConnectionUnavailable(_connectionString.Redacted));
                return;
            }

            _lastDroppedAddress = address;
            _keepAliveEnd = KeepAliveEnd.Pending;
        }

        _logger.KeepAliveStreamEnded(DescribeEndpoint(address));
    }

    bool TryConsumeKeepAliveEnd()
    {
        lock (_attemptGate)
        {
            if (_keepAliveEnd != KeepAliveEnd.Pending)
            {
                return false;
            }

            _keepAliveEnd = KeepAliveEnd.Consumed;
            return true;
        }
    }

    void RetireKeepAlive()
    {
        _connectTcs = null;
        _keepAliveAnswer = null;
        _keepAliveEnd = KeepAliveEnd.None;
    }

    bool RetireEstablishedKeepAlive()
    {
        lock (_attemptGate)
        {
            // Starting a replacement can retire the stream before a drop is announced to the lifecycle.
            if (_establishedKeepAliveAddress is not { } address)
            {
                return false;
            }

            _lastDroppedAddress = address;
            _establishedKeepAliveAddress = null;
            if (_connectTcs?.Task.IsCompletedSuccessfully == true)
            {
                RetireKeepAlive();
            }

            return true;
        }
    }

    async Task OnSessionDropped()
    {
        var droppedId = Lifecycle.ConnectionId;
        try
        {
            if (RetireEstablishedKeepAlive())
            {
                _logger.Disconnected();
                await Lifecycle.Disconnected();
            }
        }
        finally
        {
            _sessionResetPolicy.SessionDropped(droppedId);
        }
    }

    /// <summary>
    /// The capability check result, published as one snapshot so a reconnect never clears the capabilities before clearing the known flag.
    /// </summary>
    /// <param name="Capabilities">The capabilities advertised by the kernel.</param>
    /// <param name="CapabilitiesAreKnown">Whether compatibility checking established the kernel's capabilities.</param>
    /// <param name="ServerVersion">The kernel version, if available.</param>
    sealed record CompatibilityState(IReadOnlyCollection<string> Capabilities, bool CapabilitiesAreKnown, Version? ServerVersion);
}
