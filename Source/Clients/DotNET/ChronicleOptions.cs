// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Discovery;
using Cratis.Chronicle.EventSequences.Concurrency;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Reactors;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Reducers;
using Cratis.Chronicle.Registrations;
using Cratis.Chronicle.Serverless;
using Cratis.Chronicle.Sinks;
using Cratis.Chronicle.Transactions;

namespace Cratis.Chronicle;

/// <summary>
/// Represents the settings for connecting to Chronicle.
/// </summary>
/// <remarks>
/// Using the default constructor initializes the options with the development connection string
/// (<see cref="ChronicleConnectionString.Development" />), which includes the default development
/// client credentials. This is intended for local development and testing only.
/// </remarks>
/// <param name="connectionString"><see cref="ChronicleConnectionString"/> to use.</param>
/// <param name="jsonSerializerOptions">Optional <see cref="JsonSerializerOptions"/> to use. Will revert to defaults if not configured.</param>
/// <param name="concurrencyOptions">Optional <see cref="ConcurrencyOptions"/> to use. Will revert to default if not configured.</param>
/// <param name="autoDiscoverAndRegister">Optional disable automatic discovery of artifacts and registering these.</param>
/// <param name="connectTimeout">Optional timeout when connecting in seconds. Defaults to 5.</param>
public class ChronicleOptions(
    ChronicleConnectionString connectionString,
    JsonSerializerOptions? jsonSerializerOptions = null,
    ConcurrencyOptions? concurrencyOptions = null,
    bool autoDiscoverAndRegister = true,
    int connectTimeout = 5) : IValidatableObject
{
    /// <summary>
    /// The default program identifier used when none is configured.
    /// </summary>
    internal const string DefaultProgramIdentifier = "[N/A]";

    ReactorOptions _reactors = new();
    ReadModelReactorOptions _readModelReactors = new();
    ReducerOptions _reducers = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="ChronicleOptions"/> class.
    /// </summary>
    /// <remarks>
    /// This initializes the options with the development connection string
    /// (<see cref="ChronicleConnectionString.Development" />), which includes the default development
    /// client credentials.
    /// </remarks>
    public ChronicleOptions() : this(ChronicleConnectionString.Development)
    {
    }

    /// <summary>
    /// Gets the <see cref="ChronicleConnectionString"/> to use.
    /// </summary>
    public ChronicleConnectionString ConnectionString { get; set; } = connectionString;

    /// <summary>
    /// Gets or sets the client telemetry configuration.
    /// </summary>
    public ChronicleTelemetryOptions Telemetry { get; set; } = new();

    /// <summary>
    /// Gets or sets the logical lifecycle identity shared by instances of one rollout.
    /// Required for lifecycle handlers unless ActivationScope is PerProcess.
    /// </summary>
    public Occurrences.ActivationId? ActivationId { get; set; }

    /// <summary>
    /// Gets or sets whether the host supplies a logical activation or explicitly opts into per-process lifecycle.
    /// </summary>
    public Occurrences.ActivationScope ActivationScope { get; set; }

    /// <summary>
    /// Gets or sets the lifecycle delivery boundary. Application scope is the default.
    /// </summary>
    public Occurrences.LifecycleScope LifecycleScope { get; set; }

    /// <summary>
    /// Gets or sets the software version.
    /// Defaults to the version of the entry assembly (your application), extracted from the
    /// AssemblyInformationalVersion or AssemblyVersion attribute.
    /// This is included in the root causation to track which version of your application is running.
    /// </summary>
    public string SoftwareVersion { get; set; } = VersionInformation.GetVersion();

    /// <summary>
    /// Gets or sets the software commit SHA.
    /// Defaults to the commit SHA from the entry assembly's (your application's)
    /// AssemblyInformationalVersion metadata (the portion after the '+' separator).
    /// This is included in the root causation to track which commit of your application is running.
    /// </summary>
    public string SoftwareCommit { get; set; } = VersionInformation.GetCommitSha();

    /// <summary>
    /// Gets or sets the program identifier.
    /// </summary>
    public string ProgramIdentifier { get; set; } = DefaultProgramIdentifier;

    /// <summary>
    /// Gets or sets the audiences the client receives under from each event store it subscribes to automatically, by the name of
    /// the store. The subscription made for the observers declared for a store (with <see cref="Events.EventStoreAttribute"/>, a
    /// configured source event store or a projection reading another store) forwards only the events addressed to one of them;
    /// a store that is not named here, or is named with no audience, is forwarded unfiltered.
    /// </summary>
    /// <remarks>
    /// An outbox is read by every store that subscribes to it, and all subscriptions from one source share one inbox, so a
    /// store that publishes for several receivers addresses each event (<see cref="EventTags.Audience"/>) and every receiver
    /// filters on its own audience. An event that carries no audience never matches a filtered subscription.
    /// </remarks>
    public IDictionary<string, string[]> Audiences { get; set; } = new Dictionary<string, string[]>(StringComparer.Ordinal);

    /// <summary>
    /// Gets or sets the <see cref="ILoadBalancerStrategy"/> to use when the connection string holds
    /// multiple servers. When not set, the strategy named by the connection string's loadBalancer
    /// option is used, defaulting to round-robin.
    /// </summary>
    public ILoadBalancerStrategy? LoadBalancerStrategy { get; set; }

    /// <summary>
    /// Gets the <see cref="JsonSerializerOptions"/> to use.
    /// </summary>
    public JsonSerializerOptions JsonSerializerOptions { get; set; } = jsonSerializerOptions ?? new JsonSerializerOptions();

    /// <summary>
    /// Gets the <see cref="ConcurrencyOptions"/> to use for concurrency management.
    /// </summary>
    public ConcurrencyOptions ConcurrencyOptions { get; set; } = concurrencyOptions ?? new ConcurrencyOptions();

    /// <summary>
    /// Gets or sets how units of work handle event staging after completion begins.
    /// Defaults to <see cref="UnitOfWorkLifecyclePolicy.Compatibility"/> for this major version.
    /// Strict will become the default in the next major version.
    /// </summary>
    public UnitOfWorkLifecyclePolicy UnitOfWorkLifecyclePolicy { get; set; } = UnitOfWorkLifecyclePolicy.Compatibility;

    /// <summary>
    /// Gets or sets how client reactors, reducers, and typed materialized projections receive event generations.
    /// Defaults to Compatibility; Pinned requests kernel selection and release of the subscribed generation.
    /// </summary>
    public EventGenerationDelivery EventGenerationDelivery { get; set; } = EventGenerationDelivery.Compatibility;

    /// <summary>
    /// Gets a value indicating whether to automatically discover and register artifacts.
    /// </summary>
    public bool AutoDiscoverAndRegister { get; set; } = autoDiscoverAndRegister;

    /// <summary>
    /// Gets the <see cref="Registrations.ExplicitArtifacts"/> - read models, projections and reactors registered with the
    /// client explicitly rather than found by discovery, for every event store the client creates.
    /// </summary>
    /// <remarks>
    /// Register here while configuring the client - before it connects - so that every event store includes the
    /// registrations in its normal registration pass and in every re-registration after a reconnect. An event store
    /// that already exists is registered with directly, through its <see cref="IEventStore.Projections"/>,
    /// <see cref="IEventStore.ReadModels"/> and <see cref="IEventStore.Reactors"/>.
    /// </remarks>
    public ExplicitArtifacts ExplicitArtifacts { get; } = new();

    /// <summary>
    /// Gets the timeout when connecting in seconds.
    /// </summary>
    public int ConnectTimeout { get; set; } = connectTimeout;

    /// <summary>
    /// Gets or sets the default deadline for unary gRPC calls. The default is 60 seconds.
    /// </summary>
    /// <remarks>
    /// Streams and known long-running calls, such as observer completion waits and startup registration, do not
    /// get a default deadline. An explicit per-call deadline takes precedence; <see cref="DateTime.MaxValue"/>
    /// means no deadline. Use <see cref="Timeout.InfiniteTimeSpan"/> to disable the default for all calls.
    /// Expired unary calls throw <see cref="CallDeadlineExceeded"/> with an unknown outcome.
    /// </remarks>
    public TimeSpan DefaultCallDeadline { get; set; } = CallDeadlineInterceptor.DefaultDeadline;

    /// <summary>
    /// Gets or sets a value indicating whether to skip the keep-alive handshake on connect.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The default Chronicle client opens a bidirectional keep-alive stream right after connect.
    /// A background watchdog measures the time since the last server ping and, if it exceeds
    /// five seconds, treats the channel as dead — disposes the underlying gRPC channel, raises
    /// <see cref="IConnectionLifecycle.Disconnected"/>, and asks the connection to reconnect.
    /// This is exactly what a long-lived client wants: liveness detection that survives transient
    /// network glitches, kernel restarts, and silo reactivation.
    /// </para>
    /// <para>
    /// For short-lived, one-shot callers the watchdog is a hazard rather than a feature. A
    /// development-only kernel reset (<c language="csharp">IServer.ResetKernelState</c>), a CLI that issues a
    /// single command, or any other client whose lifetime is a single RPC does not benefit from
    /// liveness detection and is actively harmed by it: a single RPC that takes longer than the
    /// five-second window (for example a SQL backend wipe that has to enumerate, connect to, and
    /// drop tables across every event store / namespace / read-model database) trips the
    /// watchdog mid-call, disposes the channel out from under the in-flight call, and surfaces
    /// as <see cref="ObjectDisposedException"/> on <c language="csharp">Grpc.Net.Client.GrpcChannel</c>.
    /// </para>
    /// <para>
    /// A client that skips keep-alive does not register client-hosted observers (reactors, reducers, read model
    /// reactors and occurrences), as the kernel has no live connection to deliver events on. Registering a reactor
    /// or reducer explicitly fails with <see cref="ClientObserversRequireKeepAlive"/>. See
    /// <see cref="UseShortLivedProcess"/> for a preset suited to short-lived processes.
    /// </para>
    /// <para>
    /// Set this to <see langword="true"/> when the client will issue at most a handful of RPCs
    /// before being disposed, or when the longest RPC the client will issue can exceed five
    /// seconds of server-side processing. With keep-alive skipped the lifecycle is marked
    /// connected immediately after the gRPC channel is established, the watchdog is never
    /// started, and the channel survives for the full lifetime of the client.
    /// </para>
    /// </remarks>
    public bool SkipKeepAlive { get; set; }

    /// <summary>
    /// Gets or sets how the client registers its artifacts with the kernel when it connects.
    /// </summary>
    /// <remarks>
    /// <see cref="RegistrationMode.Inline"/> (the default) registers everything that is discovered.
    /// <see cref="RegistrationMode.EventTypesOnly"/> ensures the event store exists and registers the event types only.
    /// <see cref="RegistrationMode.AtDeployment"/> registers nothing, because another process of the application did.
    /// Only has an effect when <see cref="AutoDiscoverAndRegister"/> is enabled.
    /// </remarks>
    public RegistrationMode RegistrationMode { get; set; } = RegistrationMode.Inline;

    /// <summary>
    /// Gets or sets the serverless mode settings.
    /// </summary>
    /// <remarks>
    /// Bound from <c language="json">Cratis:Chronicle:Serverless</c>. See <see cref="UseServerless"/> for a preset.
    /// </remarks>
    [Experimental("CHRX0001", UrlFormat = "https://www.cratis.io/docs/chronicle/clients/dotnet/serverless-mode")]
    public ChronicleServerlessOptions Serverless { get; set; } = new();

    /// <summary>
    /// Gets or sets a value indicating whether to skip the server compatibility check on connect.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The client asks the server, on every connect, whether it still serves the contract this client was
    /// built against, and refuses to connect when the server says no (see
    /// <c language="csharp">Source/Kernel/Compatibility</c>). That comparison runs on the server, so it is
    /// only as current as the kernel build answering it — a kernel that has not been redeployed since a
    /// wire-compatibility defect was fixed still computes the old, incorrect verdict, and no client-side
    /// change can make it compute a different one.
    /// </para>
    /// <para>
    /// Set this to <see langword="true"/> as a deliberate escape hatch for exactly that situation — a known-safe
    /// skew against a kernel that cannot be redeployed to fix the check itself. It is not a general-purpose
    /// override: turning it on hides every other incompatibility too, including a genuine one. The
    /// connection string's <c language="csharp">skipCompatibilityCheck=true</c> option asks for the same
    /// thing; either input is enough, see <see cref="CompatibilityCheckPolicy"/>.
    /// </para>
    /// </remarks>
    public bool SkipCompatibilityCheck { get; set; }

    /// <summary>
    /// Gets or sets the maximum receive message size in bytes for gRPC messages. Defaults to 100 MB.
    /// </summary>
    public int? MaxReceiveMessageSize { get; set; } = 100 * 1024 * 1024;

    /// <summary>
    /// Gets or sets the maximum send message size in bytes for gRPC messages. Defaults to 100 MB.
    /// </summary>
    public int? MaxSendMessageSize { get; set; } = 100 * 1024 * 1024;

    /// <summary>
    /// Gets or sets a value indicating whether every reactor and reducer is observed over one stream per connection
    /// instead of one stream each. Defaults to <see langword="true"/>.
    /// </summary>
    /// <remarks>
    /// It only takes effect against a kernel that advertises the capability; an older kernel always gets one stream
    /// per reactor and reducer. Turn it off to keep per-observer streams, for example when a proxy between the client
    /// and the kernel does not suit long-lived multiplexed streams.
    /// </remarks>
    public bool MultiplexObservation { get; set; } = true;

    /// <summary>
    /// Gets or sets the settings for detecting lasting connection refusals and pacing observer-reported session resets.
    /// </summary>
    public SessionResetOptions SessionReset { get; set; } = new();

    /// <summary>
    /// Gets or sets the claim type to use for claims-based namespace resolution.
    /// This is used by the <see cref="ClaimsBasedNamespaceResolver"/> when configured via the WithClaimsBasedNamespaceResolver extension method.
    /// </summary>
    public string ClaimsBasedNamespaceResolverClaimType { get; set; } = "tenant_id";

    /// <summary>
    /// Gets or sets a value indicating whether event type generation validation is enabled.
    /// When <see langword="false"/> (the default), the client asks the Kernel to bypass migration
    /// chain validation when registering event types at generation 2 or higher. Set to
    /// <see langword="true"/> to opt into strict migration chain validation.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The Kernel only honours this flag when running the development image.
    /// The production image always enforces validation unconditionally, regardless of the value sent by the client.
    /// </para>
    /// <para>
    /// The default is <see langword="false"/> so that early-stage schema development works without
    /// any explicit configuration. Set to <see langword="true"/> to opt into strict migration
    /// chain validation on the development Kernel image.
    /// </para>
    /// </remarks>
    public bool EnableEventTypeGenerationValidation { get; set; }

    /// <summary>
    /// Gets or sets how registering the client's artifacts is retried when the kernel does not accept them.
    /// </summary>
    public RegistrationRetryOptions RegistrationRetry { get; set; } = new RegistrationRetryOptions();

    /// <summary>
    /// Gets or sets how likely artifact renames or moves are handled before registration. Defaults to Warn.
    /// Fail escalates only Warning-level reactor and event type findings, not Information-level read model findings.
    /// Failure to read the stored observers never prevents registration, even under Fail.
    /// If only the stored event types cannot be read, observer findings still apply.
    /// </summary>
    public ArtifactIdentityDriftPolicy ArtifactIdentityDrift { get; set; } = ArtifactIdentityDriftPolicy.Warn;

    /// <summary>
    /// Gets or sets how reactors are run, such as how many partitions are handled at the same time.
    /// </summary>
    public ReactorOptions Reactors
    {
        get
        {
            return _reactors;
        }
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            _reactors = value;
        }
    }

    /// <summary>
    /// Gets or sets the concurrency and pending invocation limits for read model reactors.
    /// </summary>
    public ReadModelReactorOptions ReadModelReactors
    {
        get
        {
            return _readModelReactors;
        }
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            _readModelReactors = value;
        }
    }

    /// <summary>
    /// Gets or sets how reducers are run, such as how many partitions are handled at the same time.
    /// </summary>
    public ReducerOptions Reducers
    {
        get
        {
            return _reducers;
        }
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            _reducers = value;
        }
    }

    /// <summary>
    /// Gets or sets how reactor and reducer stream starts are paced on each connection.
    /// </summary>
    public ObserverStartPacingOptions ObserverStartPacing { get; set; } = new();

    /// <summary>
    /// Gets or sets the TLS configuration.
    /// </summary>
    public Tls Tls { get; set; } = new Tls();

    /// <summary>
    /// Gets or sets the authentication configuration.
    /// </summary>
    public Authentication Authentication { get; set; } = new Authentication();

    /// <summary>
    /// Gets or sets the default <see cref="SinkTypeId"/> used when registering projections and reducers.
    /// When not explicitly configured, defaults to <see cref="WellKnownSinkTypes.MongoDB"/>.
    /// Set to <see cref="WellKnownSinkTypes.SQL"/> to persist read models into a SQL database.
    /// </summary>
    public SinkTypeId DefaultSinkTypeId { get; set; } = WellKnownSinkTypes.MongoDB;

    /// <summary>
    /// Gets or sets the default <see cref="SinkTypeId"/> used when registering graph projections, which project events onto a property graph.
    /// When not explicitly configured, defaults to <see cref="WellKnownSinkTypes.Neo4j"/>.
    /// Set to <see cref="WellKnownSinkTypes.InMemoryGraph"/> for development and tests.
    /// </summary>
    public SinkTypeId DefaultGraphSinkTypeId { get; set; } = WellKnownSinkTypes.Neo4j;

    /// <summary>
    /// Gets or sets the name of the sink configuration read models store to when they have no <see cref="SinkAttribute"/>.
    /// Empty, the default, leaves the choice to the kernel: its configured default for read models, or its own storage.
    /// </summary>
    public string DefaultSinkName { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the name of the sink configuration graphs store to when they have no <see cref="SinkAttribute"/>.
    /// Empty, the default, leaves the choice to the kernel: its configured default for graphs, or its Neo4j server.
    /// </summary>
    public string DefaultGraphSinkName { get; set; } = string.Empty;

    /// <summary>
    /// Create a <see cref="ChronicleOptions"/> from a connection string.
    /// </summary>
    /// <param name="connectionString">Connection string to create from.</param>
    /// <returns>A new <see cref="ChronicleOptions"/>.</returns>
    public static ChronicleOptions FromConnectionString(string connectionString) => FromConnectionString(new ChronicleConnectionString(connectionString));

    /// <summary>
    /// Create a <see cref="ChronicleOptions"/> from a <see cref="ChronicleConnectionString"/>.
    /// </summary>
    /// <param name="connectionString"><see cref="ChronicleConnectionString"/> to create from.</param>
    /// <returns>A new <see cref="ChronicleOptions"/>.</returns>
    public static ChronicleOptions FromConnectionString(ChronicleConnectionString connectionString) => new(connectionString)
    {
        Authentication = new Authentication()
    };

    /// <summary>
    /// Create a <see cref="ChronicleOptions"/> from the development connection string.
    /// </summary>
    /// <returns>A new <see cref="ChronicleOptions"/> configured for development.</returns>
    /// <remarks>
    /// This is a convenience method for quickly creating options for development purposes. It uses the
    /// default development connection string which points to localhost with the default development
    /// client credentials. This is not intended for production use and should only be used for local
    /// development and testing. For production scenarios, it's recommended to explicitly configure the
    /// connection string and other options as needed.
    /// </remarks>
    public static ChronicleOptions FromDevelopmentConnectionString() => FromConnectionString(ChronicleConnectionString.Development);

    /// <summary>
    /// Create a <see cref="ChronicleOptions"/> for a short-lived process, such as a command line tool, function or job.
    /// </summary>
    /// <param name="connectionString">Connection string to create from.</param>
    /// <param name="registration">The <see cref="RegistrationMode"/> to use. Defaults to <see cref="RegistrationMode.Inline"/>.</param>
    /// <returns>A new <see cref="ChronicleOptions"/>.</returns>
    /// <remarks>
    /// See <see cref="UseShortLivedProcess"/> for what this configures.
    /// </remarks>
    public static ChronicleOptions ForShortLivedProcess(string connectionString, RegistrationMode registration = RegistrationMode.Inline) =>
        ForShortLivedProcess(new ChronicleConnectionString(connectionString), registration);

    /// <summary>
    /// Create a <see cref="ChronicleOptions"/> for a short-lived process, such as a command line tool, function or job.
    /// </summary>
    /// <param name="connectionString"><see cref="ChronicleConnectionString"/> to create from.</param>
    /// <param name="registration">The <see cref="RegistrationMode"/> to use. Defaults to <see cref="RegistrationMode.Inline"/>.</param>
    /// <returns>A new <see cref="ChronicleOptions"/>.</returns>
    /// <remarks>
    /// See <see cref="UseShortLivedProcess"/> for what this configures.
    /// </remarks>
    public static ChronicleOptions ForShortLivedProcess(ChronicleConnectionString connectionString, RegistrationMode registration = RegistrationMode.Inline) =>
        FromConnectionString(connectionString).UseShortLivedProcess(registration);

    /// <summary>
    /// Create a <see cref="ChronicleOptions"/> for a serverless host, such as a function.
    /// </summary>
    /// <param name="connectionString">Connection string to create from.</param>
    /// <param name="programIdentifier">The stable name of the program.</param>
    /// <param name="receiverUrl">Optional absolute URL the kernel uses to reach the receiver of HTTP deliveries.</param>
    /// <returns>A new <see cref="ChronicleOptions"/>.</returns>
    /// <remarks>
    /// See <see cref="UseServerless"/> for what this configures.
    /// </remarks>
    [Experimental("CHRX0001", UrlFormat = "https://www.cratis.io/docs/chronicle/clients/dotnet/serverless-mode")]
    public static ChronicleOptions ForServerless(string connectionString, string programIdentifier, Uri? receiverUrl = null) =>
        ForServerless(new ChronicleConnectionString(connectionString), programIdentifier, receiverUrl);

    /// <summary>
    /// Create a <see cref="ChronicleOptions"/> for a serverless host, such as a function.
    /// </summary>
    /// <param name="connectionString"><see cref="ChronicleConnectionString"/> to create from.</param>
    /// <param name="programIdentifier">The stable name of the program.</param>
    /// <param name="receiverUrl">Optional absolute URL the kernel uses to reach the receiver of HTTP deliveries.</param>
    /// <returns>A new <see cref="ChronicleOptions"/>.</returns>
    /// <remarks>
    /// See <see cref="UseServerless"/> for what this configures.
    /// </remarks>
    [Experimental("CHRX0001", UrlFormat = "https://www.cratis.io/docs/chronicle/clients/dotnet/serverless-mode")]
    public static ChronicleOptions ForServerless(ChronicleConnectionString connectionString, string programIdentifier, Uri? receiverUrl = null) =>
        FromConnectionString(connectionString).UseServerless(programIdentifier, receiverUrl);

    /// <summary>
    /// Configure the options for a short-lived process, such as a command line tool, function or job.
    /// </summary>
    /// <param name="registration">The <see cref="RegistrationMode"/> to use. Defaults to <see cref="RegistrationMode.Inline"/>.</param>
    /// <returns>The same <see cref="ChronicleOptions"/> for chaining.</returns>
    /// <remarks>
    /// Sets <see cref="SkipKeepAlive"/> and <see cref="RegistrationMode"/>. The client then opens no keep-alive
    /// stream or watchdog and registers no client-hosted observers (reactors, reducers, read model reactors and
    /// occurrences), but can still append and read. <see cref="AutoDiscoverAndRegister"/> and
    /// <see cref="SkipCompatibilityCheck"/> are left untouched.
    /// </remarks>
    public ChronicleOptions UseShortLivedProcess(RegistrationMode registration = RegistrationMode.Inline)
    {
        SkipKeepAlive = true;
        RegistrationMode = registration;
        return this;
    }

    /// <summary>
    /// Configure the options for a serverless host, such as a function.
    /// </summary>
    /// <param name="programIdentifier">The stable name of the program.</param>
    /// <param name="receiverUrl">Optional absolute URL the kernel uses to reach the receiver of HTTP deliveries.</param>
    /// <returns>The same <see cref="ChronicleOptions"/> for chaining.</returns>
    /// <remarks>
    /// Turns serverless mode on, sets <see cref="ProgramIdentifier"/> and the receiver URL, and applies the
    /// short-lived process behavior with registration at deployment.
    /// </remarks>
    [Experimental("CHRX0001", UrlFormat = "https://www.cratis.io/docs/chronicle/clients/dotnet/serverless-mode")]
    public ChronicleOptions UseServerless(string programIdentifier, Uri? receiverUrl = null)
    {
        Serverless.Mode = ServerlessMode.Serverless;
        ProgramIdentifier = programIdentifier;
        Serverless.ReceiverUrl = receiverUrl;
        return UseShortLivedProcess(RegistrationMode.AtDeployment);
    }

    /// <inheritdoc/>
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!CallDeadlineInterceptor.IsValid(DefaultCallDeadline))
        {
            yield return new ValidationResult("DefaultCallDeadline must be positive or Timeout.InfiniteTimeSpan.", [nameof(DefaultCallDeadline)]);
        }

        if (Telemetry.EventSourceIdTracing == EventSourceIdTracing.Hashed &&
            (string.IsNullOrEmpty(Telemetry.EventSourceIdHashKey) || Telemetry.EventSourceIdHashKey.Length < IdentifierHasher.MinimumKeyLength))
        {
            yield return new ValidationResult(
                "Telemetry:EventSourceIdHashKey must be at least 32 characters when Hashed is used",
                [$"{nameof(Telemetry)}.{nameof(Telemetry.EventSourceIdHashKey)}"]);
        }

        foreach (var result in ValidateAuthentication())
        {
            yield return result;
        }
    }

    IEnumerable<ValidationResult> ValidateAuthentication()
    {
        const string httpsMessage = "must be an absolute https URL without user info";
        var hasAuthority = !string.IsNullOrWhiteSpace(Authentication.Authority);
        var hasTokenEndpoint = !string.IsNullOrWhiteSpace(Authentication.TokenEndpoint);

        if (hasAuthority && !ExternalTokenEndpoints.TryParse(Authentication.Authority, out _))
        {
            yield return new ValidationResult($"Authentication:Authority {httpsMessage}", [$"{nameof(Authentication)}.{nameof(Authentication.Authority)}"]);
        }

        if (hasTokenEndpoint && !ExternalTokenEndpoints.TryParse(Authentication.TokenEndpoint, out _))
        {
            yield return new ValidationResult($"Authentication:TokenEndpoint {httpsMessage}", [$"{nameof(Authentication)}.{nameof(Authentication.TokenEndpoint)}"]);
        }

        if (!hasAuthority && !hasTokenEndpoint)
        {
            if (!string.IsNullOrWhiteSpace(Authentication.Scope))
            {
                yield return new ValidationResult(
                    "Authentication:Scope requires Authentication:TokenEndpoint or Authentication:Authority",
                    [$"{nameof(Authentication)}.{nameof(Authentication.Scope)}"]);
            }

            yield break;
        }

        // Reading the mode is only safe when it cannot throw: no API key, and no half-specified credentials.
        if (string.IsNullOrEmpty(ConnectionString.ApiKey) &&
            TokenProviderFactory.LacksExplicitCredentials(ConnectionString) &&
            ConnectionString.AuthenticationMode == AuthenticationMode.ClientCredentials)
        {
            yield return new ValidationResult(
                "An external token authority requires client credentials (username and password) in the connection string; the development credentials are never sent to it",
                [$"{nameof(Authentication)}.{nameof(Authentication.TokenEndpoint)}"]);
        }
    }
}
