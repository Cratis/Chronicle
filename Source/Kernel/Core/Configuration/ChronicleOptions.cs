// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Observation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Configuration;

/// <summary>
/// Represents the Chronicle options.
/// </summary>
public class ChronicleOptions : IValidatableObject
{
    /// <summary>
    /// Section paths for Chronicle configuration.
    /// </summary>
    public static readonly string[] SectionPaths = ["Cratis", "Chronicle"];

    /// <summary>
    /// Configuration path for the Chronicle section.
    /// </summary>
    public static readonly string SectionPath = ConfigurationPath.Combine(SectionPaths);

    /// <summary>
    /// Port to listen on for all Chronicle traffic — gRPC and the Workbench, API and OAuth flows.
    /// Uses HTTPS with HTTP/1.1 and HTTP/2 by default, or HTTP/2-only cleartext when TLS is explicitly disabled.
    /// </summary>
    public int Port { get; init; } = 35000;

    /// <summary>
    /// Gets the maximum time to retry any bind failure with EADDRINUSE. Defaults to 30 seconds.
    /// This also delays failure for a persistent listener. Set to 00:00:00 to fail on the first bind attempt.
    /// Configure through Cratis__Chronicle__BindTimeout in the environment.
    /// </summary>
    public TimeSpan BindTimeout { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Gets the health check endpoint.
    /// </summary>
    public string HealthCheckEndpoint { get; init; } = "/health";

    /// <summary>
    /// Gets the <see cref="Configuration.Health"/> configuration for exposing the health endpoint on a dedicated port.
    /// </summary>
    public Health Health { get; init; } = new Health();

    /// <summary>
    /// Gets the dedicated port to expose the health endpoint on, or <see langword="null"/> when it is served on the main <see cref="Port"/>.
    /// </summary>
    /// <remarks>
    /// Resolves to <see cref="Health.Port"/> only when it is set and differs from the main
    /// <see cref="Port"/>. A value equal to the main port would collide with the main listener, so it falls
    /// back to serving the health endpoint on the main port.
    /// </remarks>
    public int? DedicatedHealthPort => Health.Port is { } port && port != Port ? port : null;

    /// <summary>
    /// Gets the maximum size, in bytes, of a gRPC message the kernel accepts from a client. Defaults to 100 MB.
    /// </summary>
    /// <remarks>
    /// Matches what the Chronicle clients allow themselves to send by default. ASP.NET Core would otherwise limit this to
    /// 4 MB, which fails any append of a large event, and any client-side reducer whose read model has grown past it,
    /// with a <c language="csharp">ResourceExhausted</c> status. Set to <see langword="null"/> to remove the limit.
    /// Configure through <c language="csharp">Cratis__Chronicle__MaxReceiveMessageSize</c> in the environment.
    /// </remarks>
    public int? MaxReceiveMessageSize { get; init; } = 100 * 1024 * 1024;

    /// <summary>
    /// Gets the maximum size, in bytes, of a gRPC message the kernel sends to a client. Defaults to unlimited.
    /// </summary>
    /// <remarks>
    /// Configure through <c language="csharp">Cratis__Chronicle__MaxSendMessageSize</c> in the environment.
    /// </remarks>
    public int? MaxSendMessageSize { get; init; }

    /// <summary>
    /// Gets the <see cref="Events"/> configuration.
    /// </summary>
    public Events Events { get; init; } = new Events();

    /// <summary>
    /// Gets the event stores that retain strict event type schema validation instead of allowing additive evolution.
    /// Empty by default, allowing client-owned event types to evolve additively in every event store.
    /// Kernel and system event types always retain strict generation validation.
    /// Configure array entries through Cratis__Chronicle__StrictEventTypeSchemaEventStores__0.
    /// </summary>
    public IEnumerable<string> StrictEventTypeSchemaEventStores { get; init; } = [];

    /// <summary>
    /// Gets the deprecated additive schema evolution opt-in list. This option is ignored.
    /// Additive evolution is enabled by default; use <see cref="StrictEventTypeSchemaEventStores"/> to opt out.
    /// </summary>
    [Obsolete("Ignored. Additive schema evolution is enabled by default. Use StrictEventTypeSchemaEventStores to opt out.")]
    public IEnumerable<string> AdditiveEventTypeSchemaEvolutionEventStores { get; init; } = [];

    /// <summary>
    /// Gets the shared shutdown drain configuration.
    /// </summary>
    public Shutdown Shutdown { get; init; } = new();

    /// <summary>
    /// Gets the startup configuration.
    /// </summary>
    public Startup Startup { get; init; } = new();

    /// <summary>
    /// Gets the optional startup crash dump retention configuration.
    /// </summary>
    public CrashDumps CrashDumps { get; init; } = new();

    /// <summary>
    /// Feature toggles for Chronicle.
    /// </summary>
    public Features Features { get; init; } = new Features();

    /// <summary>
    /// Gets or inits the storage configuration.
    /// </summary>
    public Storage Storage { get; init; } = new Storage();

    /// <summary>
    /// Gets or inits the SQL storage backend configuration.
    /// </summary>
    public Sql Sql { get; init; } = new Sql();

    /// <summary>
    /// Gets or inits the Neo4j graph sink configuration.
    /// </summary>
    public Neo4jOptions Neo4j { get; init; } = new Neo4jOptions();

    /// <summary>
    /// Gets or inits the compliance configuration.
    /// When <see cref="Encryption.Storage"/> is not set, the general <see cref="Storage"/> is used for compliance data.
    /// </summary>
    public Compliance Compliance { get; init; } = new Compliance();

    /// <summary>
    /// Gets the telemetry configuration.
    /// </summary>
    public Telemetry Telemetry { get; init; } = new();

    /// <summary>
    /// Gets the window in seconds for counting identical warnings and errors without exceptions. Zero disables counting.
    /// </summary>
    public int RepeatedLineWindowSeconds { get; init; } = RepeatedLineLog.DefaultWindowSeconds;

    /// <summary>
    /// Gets the memory management configuration.
    /// </summary>
    public MemoryManagement Memory { get; init; } = new MemoryManagement();

    /// <summary>
    /// Gets the observers configuration.
    /// </summary>
    public Observers Observers { get; init; } = new Observers();

    /// <summary>
    /// Gets the subscriber timeouts in whole seconds, keyed by the exact, case-sensitive full observer key.
    /// </summary>
    /// <remarks>
    /// An observer without an entry inherits <see cref="Observers.SubscriberTimeout"/>.
    /// </remarks>
    public IDictionary<string, int> ObserverSubscriberTimeouts { get; init; } = new Dictionary<string, int>(StringComparer.Ordinal);

    /// <summary>
    /// Gets the retry overrides for individual observers, keyed by the full observer key.
    /// </summary>
    /// <remarks>
    /// The key is an exact, case-sensitive match on <c language="csharp">ObserverId#EventStore#Namespace#EventSequenceId</c>.
    /// Settings an entry leaves out inherit the global <see cref="Observers"/> values. Webhooks use <see cref="Webhooks"/> retry settings and ignore these overrides.
    /// </remarks>
    public IDictionary<string, ObserverRetryOverride> ObserverRetryOverrides { get; init; } = new Dictionary<string, ObserverRetryOverride>(StringComparer.Ordinal);

    /// <summary>
    /// Gets the constraint-index repair configuration: retries, time budgets, cadence and memory caps.
    /// </summary>
    public ConstraintIndexRepairOptions ConstraintIndexRepair { get; init; } = new();

    /// <summary>
    /// Gets the limits for event sequence histogram queries.
    /// </summary>
    public Histograms Histograms { get; init; } = new();

    /// <summary>
    /// Gets the durable occurrence delivery configuration.
    /// </summary>
    public Occurrences Occurrences { get; init; } = new();

    /// <summary>
    /// Gets the scheduled append delivery configuration.
    /// </summary>
    public ScheduledAppendsOptions ScheduledAppends { get; init; } = new();

    /// <summary>
    /// Gets the configuration for bulk event import sessions.
    /// </summary>
    public Imports Imports { get; init; } = new();

    /// <summary>
    /// Gets the alerts configuration.
    /// </summary>
    public Alerts Alerts { get; init; } = new Alerts();

    /// <summary>
    /// Gets the connected clients configuration.
    /// </summary>
    public Clients ConnectedClients { get; init; } = new Clients();

    /// <summary>
    /// Gets the configuration for how the kernel takes in registrations from clients.
    /// </summary>
    public Registration Registration { get; init; } = new();

    /// <summary>
    /// Gets the limits that decide when a silo reports itself as overloaded.
    /// </summary>
    public Overload Overload { get; init; } = new Overload();

    /// <summary>
    /// Gets the server instance diagnostics configuration.
    /// </summary>
    public Servers Servers { get; init; } = new Servers();

    /// <summary>
    /// Gets the webhooks configuration.
    /// </summary>
    public Webhooks Webhooks { get; init; } = new Webhooks();

    /// <summary>
    /// Gets the polling capture byte budgets.
    /// </summary>
    public CapturesOptions Captures { get; init; } = new();

    /// <summary>
    /// Gets the HTTP capture source destination validation configuration.
    /// </summary>
    public ExternalServices ExternalServices { get; init; } = new();

    /// <summary>
    /// Gets the clustering configuration.
    /// </summary>
    public Clustering Clustering { get; init; } = new Clustering();

    /// <summary>
    /// Gets the jobs configuration.
    /// </summary>
    public Jobs Jobs { get; init; } = new Jobs();

    /// <summary>
    /// Gets the read models configuration.
    /// </summary>
    public ReadModels ReadModels { get; init; } = new ReadModels();

    /// <summary>
    /// Gets the named sinks read models and graphs store to, and which of them are the defaults.
    /// </summary>
    public SinksOptions Sinks { get; init; } = new SinksOptions();

    /// <summary>
    /// Gets or inits the trusted reverse proxies used for forwarded headers.
    /// </summary>
    public ForwardedHeaders ForwardedHeaders { get; init; } = new ForwardedHeaders();

    /// <summary>
    /// Gets the authentication configuration.
    /// </summary>
    public Authentication Authentication { get; init; } = new Authentication();

    /// <summary>
    /// Gets or inits the optional identity provider configuration.
    /// </summary>
    public IdentityProviderOptions? IdentityProvider { get; init; }

    /// <summary>
    /// Gets the encryption certificate configuration for Data Protection keys.
    /// When not configured, keys are auto-generated and stored in the database.
    /// </summary>
    public EncryptionCertificate EncryptionCertificate { get; init; } = new();

    /// <summary>
    /// Gets the pattern detection configuration.
    /// </summary>
    public PatternDetection PatternDetection { get; init; } = new PatternDetection();

    /// <summary>
    /// Gets or inits the configuration for how the Workbench is served.
    /// </summary>
    public WorkbenchOptions Workbench { get; init; } = new WorkbenchOptions();

    /// <summary>
    /// Gets or inits the TLS configuration.
    /// </summary>
    public Tls Tls { get; init; } = new Tls();

    /// <summary>
    /// Gets or inits the dedicated federation listener configuration. Federation is off by default.
    /// </summary>
    public Federation Federation { get; init; } = new Federation();

    /// <summary>
    /// Gets or inits the bootstrap client configurations.
    /// Clients defined here are registered on startup with hashed secrets.
    /// </summary>
    public IEnumerable<ClientBootstrapConfig> Clients { get; init; } = [];

    /// <summary>
    /// Adds the Chronicle configuration.
    /// </summary>
    /// <param name="services">Service collection to add to.</param>
    /// <param name="configuration">Application configuration.</param>
    /// <exception cref="InvalidConnectionFile">Thrown when a connection setting that names a file cannot be resolved.</exception>
    public static void AddConfiguration(IServiceCollection services, IConfiguration configuration) => AddConfiguration(services, configuration, null);

    /// <inheritdoc/>
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext) =>
        new Func<IEnumerable<ValidationResult>>[]
        {
            ValidateTelemetry,
            () => StorageValidation.Validate(Storage),
            ValidateFederation,
            ValidateFederationDial,
            ValidateReadModels,
            ValidatePatternDetection,
            ValidateSingleWriterLeaseAndAlerts,
            () => ObserverRetryOverrides.SelectMany(_ => _.Value.Validate(_.Key)),
            ValidateObserverSubscriberTimeouts,
            ValidateConstraintIndexRepair,
            Histograms.Validate,
            ValidateShutdown,
            ValidateSinksAsEnumerable,
            ValidateStartup,
            ValidateCrashDumps,
            ValidateWebhooks,
            ValidateCaptures,
            ValidateNeo4j
        }.SelectMany(_ => _());

    /// <summary>
    /// Adds the Chronicle configuration using the given file provider to resolve chronicle.json.
    /// </summary>
    /// <param name="services">Service collection to add to.</param>
    /// <param name="configuration">Application configuration.</param>
    /// <param name="fileProvider">The file provider, or null to use the default.</param>
    internal static void AddConfiguration(IServiceCollection services, IConfiguration configuration, IFileProvider? fileProvider)
    {
        // Load chronicle.json at the root level and bind it to the Cratis:Chronicle section
        var chronicleJsonConfig = new ConfigurationBuilder()
            .AddJsonFile(fileProvider, "chronicle.json", optional: true, reloadOnChange: true)
            .AddEnvironmentVariables(prefix: "Cratis__Chronicle__")
            .Build();

        // Preserve null timeout entries so that startup validation can reject them instead of treating them as absent.
        var timeoutEntryPrefix = $"{nameof(ObserverSubscriberTimeouts)}{ConfigurationPath.KeyDelimiter}";
        foreach (var kvp in chronicleJsonConfig.AsEnumerable().Where(kvp => kvp.Value is not null || kvp.Key.StartsWith(timeoutEntryPrefix, StringComparison.OrdinalIgnoreCase)))
        {
            configuration[$"{SectionPath}:{kvp.Key}"] = kvp.Value;
        }

        ConnectionFiles.Resolve(configuration);

        services
            .AddOptions<ChronicleOptions>()
            .BindConfiguration(SectionPath)
            .Configure<IConfiguration>((_, config) => ValidateObserverSubscriberTimeoutConfiguration(config.GetSection($"{SectionPath}:{nameof(ObserverSubscriberTimeouts)}")))
            .ValidateDataAnnotations()
            .ValidateOnStart();
    }

    static void ValidateObserverSubscriberTimeoutConfiguration(IConfigurationSection section)
    {
        if (section.Value is not null)
        {
            throw new OptionsValidationException(Options.DefaultName, typeof(ChronicleOptions), [$"{section.Path} must map full observer keys to whole seconds."]);
        }

        // The configuration binder can silently skip invalid dictionary values.
        foreach (var entry in section.GetChildren())
        {
            if (entry.GetChildren().Any() || !int.TryParse(entry.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out _))
            {
                throw new OptionsValidationException(Options.DefaultName, typeof(ChronicleOptions), [$"{entry.Path} must be a whole number of seconds."]);
            }
        }
    }

    IEnumerable<ValidationResult> ValidateObserverSubscriberTimeouts()
    {
        var maximumSeconds = (int)ObserverSubscriberResponseTimeout.Ceiling.TotalSeconds;
        foreach (var (key, seconds) in ObserverSubscriberTimeouts)
        {
            var member = $"{nameof(ObserverSubscriberTimeouts)}[{key}]";
            if (!ObserverRetryOverride.IsFullObserverKey(key))
            {
                yield return new ValidationResult(
                    $"{member} must be a full observer key '<observer id>#<event store>#<namespace>#<event sequence id>'.",
                    [member]);
            }

            if (seconds < 1 || seconds > maximumSeconds)
            {
                yield return new ValidationResult($"{member} must be between 1 and {maximumSeconds} seconds, inclusive.", [member]);
            }
        }
    }

    IEnumerable<ValidationResult> ValidateConstraintIndexRepair() => ConstraintIndexRepair.Validate();

    IEnumerable<ValidationResult> ValidateTelemetry()
    {
        if (Telemetry.RequiresHashKey && !HasValidHashKey())
        {
            yield return new ValidationResult(
                "Telemetry:EventSourceIdHashKey must be at least 32 characters when Hashed is used",
                [$"{nameof(Telemetry)}.{nameof(Telemetry.EventSourceIdHashKey)}"]);
        }
    }

    bool HasValidHashKey() =>
        !string.IsNullOrEmpty(Telemetry.EventSourceIdHashKey) && Telemetry.EventSourceIdHashKey.Length >= IdentifierHasher.MinimumKeyLength;

    IEnumerable<ValidationResult> ValidateFederation()
    {
        if (Federation.Enabled && (Federation.Port == Port || Federation.Port == DedicatedHealthPort))
        {
            yield return new ValidationResult(
                "Federation:Port must differ from the main port and the dedicated health port; federation is served on its own listener.",
                [$"{nameof(Federation)}.{nameof(Federation.Port)}"]);
        }
    }

    IEnumerable<ValidationResult> ValidateFederationDial()
    {
        if (Federation.Dial.Enabled && string.Equals(Federation.Dial.EventStore, EventStoreName.System.Value, StringComparison.OrdinalIgnoreCase))
        {
            yield return new ValidationResult(
                "Federation:Dial:EventStore cannot be the System event store when dialing is enabled.",
                [$"{nameof(Federation)}.{nameof(Federation.Dial)}.{nameof(Federation.Dial.EventStore)}"]);
        }
    }

    IEnumerable<ValidationResult> ValidateReadModels()
    {
        if (ReadModels.MaxBatchSize <= 0)
        {
            yield return new ValidationResult(
                "ReadModels.MaxBatchSize must be greater than zero.",
                [$"{nameof(ReadModels)}.{nameof(ReadModels.MaxBatchSize)}"]);
        }

        if (ReadModels.MaxSnapshotsPerPage <= 0)
        {
            yield return new ValidationResult(
                "ReadModels.MaxSnapshotsPerPage must be greater than zero.",
                [$"{nameof(ReadModels)}.{nameof(ReadModels.MaxSnapshotsPerPage)}"]);
        }

        if (ReadModels.Futures.ReadmitBatchSize <= 0)
        {
            yield return new ValidationResult(
                "ReadModels.Futures.ReadmitBatchSize must be greater than zero.",
                [$"{nameof(ReadModels)}.{nameof(ReadModels.Futures)}.{nameof(ReadModels.Futures.ReadmitBatchSize)}"]);
        }

        if (ReadModels.Futures.PendingCap < 0)
        {
            yield return new ValidationResult(
                "ReadModels.Futures.PendingCap must be non-negative.",
                [$"{nameof(ReadModels)}.{nameof(ReadModels.Futures)}.{nameof(ReadModels.Futures.PendingCap)}"]);
        }

        if (ReadModels.Futures.ParkAge < TimeSpan.Zero)
        {
            yield return new ValidationResult(
                "ReadModels.Futures.ParkAge must be non-negative.",
                [$"{nameof(ReadModels)}.{nameof(ReadModels.Futures)}.{nameof(ReadModels.Futures.ParkAge)}"]);
        }

        if (ReadModels.Futures.ReprobeInterval <= TimeSpan.Zero || ReadModels.Futures.ReprobeInterval > TimeSpan.FromDays(1))
        {
            yield return new ValidationResult(
                "ReadModels.Futures.ReprobeInterval must be greater than zero and at most one day.",
                [$"{nameof(ReadModels)}.{nameof(ReadModels.Futures)}.{nameof(ReadModels.Futures.ReprobeInterval)}"]);
        }
    }

    IEnumerable<ValidationResult> ValidatePatternDetection()
    {
        if (PatternDetection.MaximumResidentScopes <= 0)
        {
            yield return new ValidationResult(
                "PatternDetection.MaximumResidentScopes must be greater than zero.",
                [$"{nameof(PatternDetection)}.{nameof(PatternDetection.MaximumResidentScopes)}"]);
        }
    }

    IEnumerable<ValidationResult> ValidateSingleWriterLeaseAndAlerts()
    {
        var alertErrors = Alerts.Conditions
            .Where(_ => _.Value.RaiseAfter < TimeSpan.Zero)
            .Select(_ => new ValidationResult(
                $"Alerts.Conditions['{_.Key}'].RaiseAfter must be non-negative; zero raises immediately.",
                [$"{nameof(Alerts)}.{nameof(Alerts.Conditions)}[{_.Key}].{nameof(AlertConditionOptions.RaiseAfter)}"]));
        return ValidateSingleWriterLease().Concat(alertErrors);
    }

    IEnumerable<ValidationResult> ValidateSinksAsEnumerable()
    {
        if (ValidateSinks() is { } sinksError) yield return sinksError;
    }

    IEnumerable<ValidationResult> ValidateStartup()
    {
        if (Startup.BusySiloWaitLimit < TimeSpan.Zero)
        {
            yield return new ValidationResult("Startup.BusySiloWaitLimit must be non-negative.", [$"{nameof(Startup)}.{nameof(Configuration.Startup.BusySiloWaitLimit)}"]);
        }
    }

    IEnumerable<ValidationResult> ValidateCrashDumps()
    {
        if (CrashDumps.Retain < 0)
        {
            yield return new ValidationResult("CrashDumps.Retain must be non-negative.", ["CrashDumps.Retain"]);
        }
    }

    IEnumerable<ValidationResult> ValidateWebhooks()
    {
        if (!Webhooks.Probe.HasValidTiming)
        {
            yield return new ValidationResult("Invalid webhook probe timing settings.", [$"{nameof(Webhooks)}.{nameof(Configuration.Webhooks.Probe)}"]);
        }
    }

    IEnumerable<ValidationResult> ValidateCaptures()
    {
        if (Captures.MaximumResponseBytes <= 0)
        {
            yield return new ValidationResult("Captures.MaximumResponseBytes must be positive.", ["Captures.MaximumResponseBytes"]);
        }

        if (Captures.MaximumPages <= 0)
        {
            yield return new ValidationResult("Captures.MaximumPages must be positive.", ["Captures.MaximumPages"]);
        }

        if (Captures.MaximumSnapshotBytes <= 0)
        {
            yield return new ValidationResult("Captures.MaximumSnapshotBytes must be positive.", ["Captures.MaximumSnapshotBytes"]);
        }
    }

    IEnumerable<ValidationResult> ValidateNeo4j()
    {
        if (Neo4j.MaxConnectionPoolSize is { } poolSize && poolSize <= 0 && poolSize != -1)
        {
            yield return new ValidationResult(
                "Neo4j.MaxConnectionPoolSize must be greater than zero, or -1 for an unlimited pool.",
                [$"{nameof(Neo4j)}.{nameof(Neo4jOptions.MaxConnectionPoolSize)}"]);
        }

        if (Neo4j.ConnectionAcquisitionTimeout is { } timeout && timeout <= TimeSpan.Zero)
        {
            yield return new ValidationResult(
                "Neo4j.ConnectionAcquisitionTimeout must be greater than zero.",
                [$"{nameof(Neo4j)}.{nameof(Neo4jOptions.ConnectionAcquisitionTimeout)}"]);
        }
    }

    IEnumerable<ValidationResult> ValidateShutdown()
    {
        if (Shutdown.HostShutdownReserve <= TimeSpan.Zero)
        {
            yield return new ValidationResult("Shutdown.HostShutdownReserve must be greater than zero.", ["Shutdown.HostShutdownReserve"]);
        }

        if (Shutdown.DrainTimeout < TimeSpan.Zero)
        {
            yield return new ValidationResult("Shutdown.DrainTimeout must not be negative; zero disables the drain.", ["Shutdown.DrainTimeout"]);
        }
    }

    ValidationResult? ValidateSinks()
    {
        try
        {
            Sinks.Validate();
            return null;
        }
        catch (InvalidSinkConfiguration exception)
        {
            return new ValidationResult(exception.Message, [nameof(Sinks)]);
        }
    }

    IEnumerable<ValidationResult> ValidateSingleWriterLease()
    {
        if (Clustering.SingleWriterLease.Ttl < TimeSpan.FromSeconds(5))
        {
            yield return new ValidationResult("Clustering.SingleWriterLease.Ttl must be at least five seconds.", ["Clustering.SingleWriterLease.Ttl"]);
        }

        if (Clustering.SingleWriterLease.AcquireTimeout < TimeSpan.Zero)
        {
            yield return new ValidationResult("Clustering.SingleWriterLease.AcquireTimeout must be non-negative.", ["Clustering.SingleWriterLease.AcquireTimeout"]);
        }

        if (Clustering.SingleWriterLease.StandbyStartupTimeout < TimeSpan.Zero)
        {
            yield return new ValidationResult("Clustering.SingleWriterLease.StandbyStartupTimeout must be non-negative.", ["Clustering.SingleWriterLease.StandbyStartupTimeout"]);
        }
    }
}
