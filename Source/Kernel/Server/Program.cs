// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Reflection;
using System.Security.Cryptography.X509Certificates;
using Cratis.Arc.MongoDB;
using Cratis.Chronicle.Clients;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Diagnostics.OpenTelemetry;
using Cratis.Chronicle.Federation;
using Cratis.Chronicle.Observation.Webhooks;
using Cratis.Chronicle.Server;
using Cratis.Chronicle.Server.Authentication;
using Cratis.Chronicle.Server.Observation.Webhooks;
using Cratis.Chronicle.Setup;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Security;
using Cratis.Chronicle.Storage.Sql.Schema;
using Cratis.Chronicle.Workbench;
using Cratis.DependencyInjection;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.Server.Kestrel.Transport.Sockets;
using Microsoft.Extensions.Options;
using ProtoBuf.Grpc.Configuration;
using ProtoBuf.Grpc.Server;

ILogger<Kernel>? logger = null;
ServiceProvider? loggingServices = null;

// Route process-level unhandled exceptions through the logging pipeline so they reach the
// configured ILogger sinks and the OpenTelemetry exporter - not just the console. Until the
// logger is resolved (and if logging itself fails), fall back to writing to the console. (#1343)
AppDomain.CurrentDomain.UnhandledException += (_, args) =>
{
    if (args.ExceptionObject is Exception exception)
    {
        LogCrash(log => log.UnhandledException(exception, args.IsTerminating), exception);
    }
    else
    {
        Console.WriteLine(args.ExceptionObject);
    }

    if (args.IsTerminating)
    {
        // Leave an exit code that says what happened, instead of the runtime's abort code (reported as 139).
        ReleaseLogging();
        Console.Out.Flush();
        Environment.Exit(BackgroundFaults.UnhandledExceptionExitCode);
    }
};

var unobservedFailures = new RepeatedFailureLog(RepeatedFailureLog.DefaultWindow, 1, TimeProvider.System);
await using var unobservedFailuresReport = new Timer(_ => ReportUnobservedFailures(false), null, RepeatedFailureLog.DefaultWindow, RepeatedFailureLog.DefaultWindow);
TaskScheduler.UnobservedTaskException += (_, args) =>
{
    args.SetObserved();
    var owner = BackgroundFaults.DescribeOwner(args.Exception);

    // One entry per owner in each window: thousands of the same unobserved failure are one fact.
    if (!unobservedFailures.ShouldWrite(owner, LogLevel.Error, args.Exception))
    {
        return;
    }

    if (BackgroundFaults.IsTransient(args.Exception))
    {
        LogCrash(log => log.UnobservedTransientTaskException(args.Exception, owner), args.Exception);
    }
    else
    {
        LogCrash(log => log.UnobservedTaskException(args.Exception, owner), args.Exception);
    }
};

// Force invariant culture for the Kernel
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;

SchemaCommand schemaCommand;
EncryptionKeyCommand encryptionKeyCommand;
try
{
    schemaCommand = SchemaCommand.Parse(args);
    encryptionKeyCommand = EncryptionKeyCommand.Parse(schemaCommand.RemainingArgs);
    if (encryptionKeyCommand.Verify && schemaCommand.Action != SchemaAction.None)
    {
        throw new ArgumentException($"{EncryptionKeyCommand.VerifyFlag} cannot be combined with schema actions.");
    }

    if (encryptionKeyCommand.Migrate && schemaCommand.Action != SchemaAction.None)
    {
        throw new ArgumentException($"{EncryptionKeyCommand.MigrateFlag} cannot be combined with schema actions.");
    }
}
catch (ArgumentException exception)
{
    await Console.Error.WriteLineAsync(exception.Message);
    return 4;
}

var builder = WebApplication.CreateBuilder(encryptionKeyCommand.RemainingArgs);

#pragma warning disable ASP0000 // Do not call 'IServiceCollection.BuildServiceProvider' in 'ConfigureServices'
loggingServices = builder.Logging.Services.BuildServiceProvider();
#pragma warning restore ASP0000 // Do not call 'IServiceCollection.BuildServiceProvider' in 'ConfigureServices'
logger = loggingServices
    .GetRequiredService<ILoggerFactory>()
    .CreateLogger<Kernel>();
builder.Services.AddOptions<HostOptions>()
    .Configure<IOptions<ChronicleOptions>>((options, chronicle) => options.ShutdownTimeout = chronicle.Value.Shutdown.HostShutdownTimeout);
var assembly = Assembly.GetExecutingAssembly();
logger.ServerStarting(assembly.GetName().Version?.ToString() ?? "unknown");

var env = Environment.GetEnvironmentVariables();

try
{
    ChronicleOptions.AddConfiguration(builder.Services, builder.Configuration);
}
catch (InvalidConnectionFile exception)
{
    await Console.Error.WriteLineAsync(exception.Message);
    return 4;
}

ChronicleOptions chronicleOptions;
SchemaAction schemaAction;
try
{
    schemaAction = schemaCommand.Action != SchemaAction.None
        ? schemaCommand.Action
        : builder.Configuration.GetValue<SchemaAction>($"{ChronicleOptions.SectionPath}:Storage:SchemaAction");
    if (!Enum.IsDefined(schemaAction))
    {
        throw new ArgumentException("Storage.SchemaAction is invalid.");
    }

    if (schemaAction != SchemaAction.None)
    {
        builder.Configuration[$"{ChronicleOptions.SectionPath}:Storage:SchemaMode"] =
            (schemaAction == SchemaAction.VerifyAndExit ? SchemaMode.Verify : SchemaMode.Migrate).ToString();
    }

    chronicleOptions = builder.Configuration.GetSection(ChronicleOptions.SectionPath).Get<ChronicleOptions>() ?? new ChronicleOptions();
    if (string.IsNullOrWhiteSpace(chronicleOptions.Storage.Type) && StorageTypeInference.Infer(chronicleOptions.Storage.ConnectionDetails) is { } inferredStorageType)
    {
        builder.Configuration[$"{ChronicleOptions.SectionPath}:Storage:Type"] = inferredStorageType;
        chronicleOptions = builder.Configuration.GetSection(ChronicleOptions.SectionPath).Get<ChronicleOptions>() ?? new ChronicleOptions();
        logger.StorageTypeInferred(inferredStorageType);
    }

    if (!Enum.IsDefined(chronicleOptions.Storage.SchemaMode))
    {
        throw new ArgumentException("Storage.SchemaMode is invalid.");
    }

    if (!Enum.IsDefined(chronicleOptions.Compliance.Encryption.LegacyKeyHandling))
    {
        throw new ArgumentException("Compliance.Encryption.LegacyKeyHandling is invalid.");
    }
}
catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
{
    await Console.Error.WriteLineAsync(exception.Message);
    return 4;
}

if (schemaAction != SchemaAction.None)
{
    return await SchemaCommandRunner.Run(schemaCommand, chronicleOptions, schemaAction, builder.Configuration);
}

if (chronicleOptions.Storage.SchemaMode == SchemaMode.Verify && string.Equals(chronicleOptions.Storage.Type, StorageType.InMemory, StringComparison.OrdinalIgnoreCase))
{
    SchemaProvisionerLogging.SchemaModeIgnored(logger, chronicleOptions.Storage.Type);
}

ClusteringStorageValidation.Validate(chronicleOptions);
try
{
    chronicleOptions.Sinks.Validate();
}
catch (InvalidSinkConfiguration exception)
{
    await Console.Error.WriteLineAsync(exception.Message);
    return 4;
}

KernelStartupDiagnostics.ReportIdentityProviderCertificate(chronicleOptions, logger);
KernelStartupDiagnostics.ReportLegacySchemaEvolution(chronicleOptions, logger);
KernelStartupDiagnostics.ReportSubscriberTimeout(chronicleOptions, logger);
KernelStartupDiagnostics.ReportGrainDirectory(chronicleOptions, logger);
await CrashDumpRetention.Apply(CrashDumpSettings.Read(Environment.GetEnvironmentVariable), chronicleOptions.CrashDumps.Retain, logger);
ForwardedHeadersTrust.Configure(builder.Services, chronicleOptions);

// A trusted proxy's identity headers are only accepted from the proxy itself, which needs the connection's own peer
// address - recorded here, before forwarded headers replace it with the client's.
if (chronicleOptions.Authentication.Enabled && chronicleOptions.Authentication.Http.IsTrustedProxy)
{
    ImmediatePeerStartupFilter.Register(builder.Services);
}
var isSqlStorage = string.Equals(chronicleOptions.Storage.Type, StorageType.Sqlite, StringComparison.OrdinalIgnoreCase)
    || string.Equals(chronicleOptions.Storage.Type, StorageType.MsSql, StringComparison.OrdinalIgnoreCase)
    || string.Equals(chronicleOptions.Storage.Type, StorageType.PostgreSql, StringComparison.OrdinalIgnoreCase);
var isInMemoryStorage = string.Equals(chronicleOptions.Storage.Type, StorageType.InMemory, StringComparison.OrdinalIgnoreCase);
var localhostGuard = LocalhostClusteringGuard.Decide(chronicleOptions);
builder.Services.AddHttpContextAccessor();

// An exception that escapes every other handler is answered with a generic Problem Details response, without its
// details. The startup filter goes first so the handler wraps the middleware every other startup filter adds.
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.Insert(0, ServiceDescriptor.Transient<IStartupFilter, ExceptionHandlerStartupFilter>());
builder.Services.AddSingleton<IFederationCaller, HttpFederationCaller>();
builder.Services.AddSingleton<FederationListenerCertificate>();
builder.Services.AddHostedService<FederationEnrollmentWorker>();
builder.Services.AddHealthChecks().AddCheck<StartupHealthCheck>("startup");

if (chronicleOptions.Features.Api)
{
    builder.Services.AddChronicleWorkbenchApi();
}

#if DEVELOPMENT
builder.Services.AddSingleton(Cratis.Chronicle.DevelopmentTools.ObserverDevelopmentResetPermission.Granted);
const bool developmentBuild = true;
#else
const bool developmentBuild = false;
#endif

KernelStartupDiagnostics.ReportIgnoredDevelopmentOnlySettings(builder.Configuration, logger, developmentBuild);

// Kestrel keeps the selected certificate alive for every TLS handshake until process shutdown.
var certificate = KernelCertificateSelection.Select(chronicleOptions, logger, developmentBuild);

// A certificate read from a file is served through a holder that picks up a renewed file, so cert-manager renewals need no restart.
var reloadingCertificate = certificate is not null && !string.IsNullOrEmpty(chronicleOptions.Tls.CertificatePath) && File.Exists(chronicleOptions.Tls.CertificatePath)
    ? new ReloadingCertificate(
        chronicleOptions.Tls,
        certificate,
        reloaded => logger.TlsCertificateReloaded(reloaded.Subject, reloaded.Thumbprint, new DateTimeOffset(reloaded.NotAfter)),
        logger.TlsCertificateReloadFailed)
    : null;

// The authorities stored with the certificate are loaded once here, so the first peer handshake after boot sees them.
// A failed load is logged and leaves an empty bundle; it never blocks boot, and the refresher retries it.
var clusterAuthorities = reloadingCertificate is null
    ? null
    : new ClusterCertificateAuthorities(chronicleOptions.Tls, TimeProvider.System, logger);
#pragma warning disable RCS1075 // Boot must survive any failure here, even one from the logger itself.
try
{
    clusterAuthorities?.Refresh(reloadingCertificate!.Current);
}
catch (Exception)
{
    // Nothing here may stop the kernel from booting; the refresher retries the load on its next tick.
}
#pragma warning restore RCS1075

// Refreshing and expiry reporting run on a timer, never on a handshake, and only when there is a certificate file to watch.
if (reloadingCertificate is not null)
{
    builder.Services.AddHostedService(sp => new ReloadingCertificateRefresher(
        reloadingCertificate,
        TimeSpan.FromSeconds(30),
        TimeProvider.System,
        sp.GetRequiredService<ILogger<Kernel>>(),
        [clusterAuthorities!.Refresh],
        sp.GetRequiredKeyedService<Cratis.Metrics.IMeter<ReloadingCertificateRefresher>>(Cratis.Chronicle.Concepts.WellKnown.MeterName).ActualMeter));
}

var listeners = new List<(int Port, HttpProtocols Protocols, X509Certificate2? Certificate)>();
KernelListeners.Configure(chronicleOptions, certificate, logger, (port, protocols, listenerCertificate) =>
    listeners.Add((port, protocols, listenerCertificate)));
var federationCertificate = FederationListener.LoadCertificate(chronicleOptions);
var federationListeners = new List<(int Port, X509Certificate2? Certificate)>();
FederationListener.Configure(chronicleOptions, federationCertificate, (port, listenerCertificate) =>
    federationListeners.Add((port, listenerCertificate)));
logger.ServerListening(chronicleOptions.Port);

// Bind the listener ports before the host is built: building and starting it opens outgoing connections
// (MongoDB among them), and one of those can be given a listener port as its ephemeral source port. (#5399)
using var reservedListenSockets = ReservedListenSockets.Reserve(listeners.Select(_ => _.Port).Concat(federationListeners.Select(_ => _.Port)));

builder.Services.AddOptions<SocketTransportOptions>().Configure<IHostApplicationLifetime>((options, lifetime) =>
    options.CreateBoundListenSocket = endpoint => reservedListenSockets.Take(endpoint)
        ?? ResilientListenSocket.Bind(endpoint, chronicleOptions.BindTimeout, logger, lifetime.ApplicationStopping));

builder.WebHost.UseKestrel(options =>
{
    foreach (var listener in listeners)
    {
        options.ListenAnyIP(listener.Port, listenOptions =>
        {
            listenOptions.Protocols = listener.Protocols;
            if (listener.Certificate is not null)
            {
                if (reloadingCertificate is not null && ReferenceEquals(listener.Certificate, certificate))
                {
                    listenOptions.UseHttps(https => https.ServerCertificateSelector = (_, _) => reloadingCertificate.Current);
                }
                else
                {
                    listenOptions.UseHttps(listener.Certificate);
                }
            }
        });
    }

    // The federation listener is HTTP/2 only and TLS 1.3 only. Every route requires a client certificate (the middleware
    // below enforces it per route) except redeeming an enrollment, which is how a peer without a certificate gets one,
    // so the handshake asks for a certificate but accepts a connection without one. Identity is decided per route: by
    // pin for the pull service, and by chain and registry for renewal.
    foreach (var federation in federationListeners)
    {
        options.ListenAnyIP(federation.Port, listenOptions =>
        {
            listenOptions.Protocols = HttpProtocols.Http2;
            if (federation.Certificate is null)
            {
                // Hosted federation issues the listener certificate from its own authority, which only exists once the
                // kernel is running, so it is selected per handshake. Until it exists handshakes are refused.
                listenOptions.UseHttps(new Microsoft.AspNetCore.Server.Kestrel.Https.TlsHandshakeCallbackOptions
                {
                    OnConnection = context =>
                    {
                        var certificateContext = options.ApplicationServices.GetRequiredService<FederationListenerCertificate>().Current;
                        if (certificateContext is null)
                        {
                            context.Connection.Abort();
                        }

                        return ValueTask.FromResult(new System.Net.Security.SslServerAuthenticationOptions
                        {
                            ServerCertificateContext = certificateContext,
#pragma warning disable CA5398 // Federation deliberately accepts TLS 1.3 only (decision 0027), never what the OS happens to choose.
                            EnabledSslProtocols = System.Security.Authentication.SslProtocols.Tls13,
#pragma warning restore CA5398
                            ClientCertificateRequired = true,
#pragma warning disable CA5359 // Identity is decided per route (pin, or chain and registry), and a connection without a certificate is allowed for enrollment.
                            RemoteCertificateValidationCallback = static (_, _, _, _) => true,
#pragma warning restore CA5359
                            ApplicationProtocols = [System.Net.Security.SslApplicationProtocol.Http2]
                        });
                    }
                });
                return;
            }

            listenOptions.UseHttps(https =>
            {
                https.ServerCertificate = federation.Certificate;
#pragma warning disable CA5398 // Federation deliberately accepts TLS 1.3 only (decision 0027), never what the OS happens to choose.
                https.SslProtocols = System.Security.Authentication.SslProtocols.Tls13;
#pragma warning restore CA5398
                https.ClientCertificateMode = Microsoft.AspNetCore.Server.Kestrel.Https.ClientCertificateMode.AllowCertificate;
                https.AllowAnyClientCertificate();
            });
        });
    }

    Cratis.Chronicle.Services.Host.KestrelHttp2Limits.Apply(options.Limits.Http2);
});

var hostBuilder = builder.Host
.UseDefaultServiceProvider(_ =>
{
    _.ValidateScopes = false;
    _.ValidateOnBuild = false;
})
.AddCratisArc(KernelHostComposition.ConfigureArc)
.AddCratisMongoDB(
   configureOptions: mongo =>
   {
       if (!isSqlStorage && !isInMemoryStorage)
       {
           mongo.Server = chronicleOptions.Storage.ConnectionDetails;
           mongo.Database = Cratis.Chronicle.Storage.MongoDB.DatabaseNames.WithPrefix(
               Cratis.Chronicle.Storage.MongoDB.WellKnownDatabaseNames.Chronicle,
               chronicleOptions.Storage.DatabaseNamePrefix);
       }
       else
       {
           // Placeholder values required to pass MongoDBOptions validation.
           // MongoDB services are removed from the DI container in SQL and in-memory modes and will not connect.
           mongo.Server = "mongodb://localhost:27017";
           mongo.Database = "chronicle_placeholder";
       }
   },
   builder => builder.WithCamelCaseNamingPolicy());

hostBuilder
   .UseOrleans(_ =>
   {
       var clustering = chronicleOptions.Clustering;
       if (clustering.Type is ClusteringType.MongoDB or ClusteringType.Sql)
       {
           // Membership is wired by WithMongoDB or WithSql below. Nodes sharing the
           // same storage and cluster id form one cluster.
           _.Configure<Orleans.Configuration.ClusterOptions>(options =>
           {
               options.ClusterId = clustering.ClusterId;
               options.ServiceId = clustering.ServiceId;
           });

           // Self-heal the membership table: Orleans ships with the defunct-silo sweep disabled,
           // so dead entries from restarts and failed rollouts accumulate until new nodes cannot join.
           _.Configure<Orleans.Configuration.ClusterMembershipOptions>(options => ClusterMembershipConfiguration.Apply(clustering, options));
       }
       else if (localhostGuard == LocalhostClusteringGuardAction.Lease)
       {
           _.AddSingleWriterLease();
       }
       else if (localhostGuard == LocalhostClusteringGuardAction.Warn)
       {
           logger.LocalhostClusteringAgainstSharedStorage();
       }

       if (chronicleOptions.Clustering.SingleWriterLease.Standby && localhostGuard != LocalhostClusteringGuardAction.Lease)
       {
           logger.StandbyWithoutSingleWriterLease();
       }

       ClusterEndpointConfiguration.Configure(_, clustering);
       ClusterTransportSecurity.Configure(_, clustering, reloadingCertificate, clusterAuthorities, logger);

       // Applies to all clustering types, and to calls a silo makes to itself as well as to a
       // sibling. Startup work that fans out across everything the server holds grows with the
       // deployment while Orleans' 30 second default does not, so this is the knob that lets an
       // operator get a server that has outgrown it to start again.
       //
       // All three have to be set, and SystemResponseTimeout is the one that actually governs the
       // call this exists for. A grain service is a system target, and Orleans times system target
       // calls out against SystemResponseTimeout rather than ResponseTimeout - so setting only the
       // latter leaves the startup path that needs the larger budget still on the 30 second
       // default while appearing to have been configured. The startup task also reaches its grain
       // services through the client the silo hosts for itself, which is bound by the client's own
       // timeout, hence all three.
       _.Configure<Orleans.Configuration.SiloMessagingOptions>(options =>
       {
           options.ResponseTimeout = clustering.ResponseTimeout;
           options.SystemResponseTimeout = clustering.ResponseTimeout;
       });
       _.Configure<Orleans.Configuration.ClientMessagingOptions>(options => options.ResponseTimeout = clustering.ResponseTimeout);

       _.AddChronicleToSilo(chronicleBuilder =>
       {
           if (isInMemoryStorage)
               chronicleBuilder.WithInMemory(chronicleOptions);
           else if (isSqlStorage)
               chronicleBuilder.WithSql(chronicleOptions);
           else
               chronicleBuilder.WithMongoDB(chronicleOptions);

           chronicleBuilder.WithVaultComplianceStorage(chronicleOptions);
           chronicleBuilder.WithAzureKeyVaultComplianceStorage(chronicleOptions);
       });
   })
   .ConfigureServices((context, services) =>
   {
       services.AddCodeFirstGrpcReflection();

       services
          .AddBindingsByConvention()
          .AddChronicleTelemetry(context.Configuration)
          .AddSelfBindings()
          .AddGrpcServices()
          .AddSingleton(BinderConfiguration.Default);

       // Override Core's unavailable-provider fallback after convention binding.
       services.AddSingleton<IManagedIdentityTokens, AzureIdentityManagedIdentityTokens>();

       // Lets an HTTP storage connection resolver authenticate with Microsoft Entra ID (AzureCredential).
       // Inert unless storage.connectionResolution configures that authentication type.
       services.AddAzureConnectionResolverAuthentication();

       // Add authentication services
       services.AddChronicleAuthentication(chronicleOptions);

       // Convention binding and authentication setup auto-register the storage implementations of every
       // referenced backend (MongoDB, SQL, and in-memory) alongside each other. Orleans resolves
       // IEnumerable<T> returning all, so the implementations of the backends that are NOT active must be
       // removed to prevent DI failures (e.g. MongoDB types require a MongoDB connection, SQL types require
       // ITableMigrator<>). This removal runs last to catch any backend types added by all extensions.
       //
       // Sink factories are exempt: every backend's ISinkFactory resolves its infrastructure dependency
       // lazily inside CreateFor rather than its constructor, so it is always safe to keep registered.
       // ChronicleOptions.DefaultSinkTypeId (a read-model sink choice) is independent of the Kernel's
       // storage backend - e.g. an app can run the Kernel on MongoDB while projecting some read models
       // to the in-memory sink - so removing a sink namespace here would break that combination.
       var activeBackendNamespace = "Cratis.Chronicle.Storage.MongoDB";
       if (isInMemoryStorage)
           activeBackendNamespace = "Cratis.Chronicle.Storage.InMemory";
       else if (isSqlStorage)
           activeBackendNamespace = "Cratis.Chronicle.Storage.Sql";

       string[] backendNamespaces =
       [
           "Cratis.Chronicle.Storage.InMemory",
           "Cratis.Chronicle.Storage.Sql",
           "Cratis.Chronicle.Storage.MongoDB"
       ];

       var inactiveStorageDescriptors = services
           .Where(sd =>
           {
               var ns = sd.ImplementationType?.Namespace;
               return ns is not null
                   && Array.Exists(backendNamespaces, ns.StartsWith)
                   && !ns.StartsWith(activeBackendNamespace)
                   && !ns.Contains(".Sinks", StringComparison.Ordinal);
           })
           .ToList();
       foreach (var descriptor in inactiveStorageDescriptors)
           services.Remove(descriptor);

       services.UseDeferredSiloStart();
       services.AddStorageAuthorizationHealthCheck();
   });

// Failures with exceptions and identical lines without exceptions are counted in separate windows.
RepeatedFailureLoggerProvider.ThrottleRepeatedFailures(builder.Services, TimeSpan.FromSeconds(chronicleOptions.RepeatedLineWindowSeconds));
var app = builder.Build();
_ = app.Services.GetRequiredService<IShutdownDrainBudget>();

logger = app.Services.GetRequiredService<ILogger<Kernel>>();
logger.ServerConfigured();

// Look for encryption keys stored under earlier names before anything starts. A layout that cannot be used, or
// --verify-encryption-keys, --migrate-encryption-keys, or keys still needing the upgrade while the configured handling
// refuses them, ends the process here; otherwise the counts are logged and startup continues.
var encryptionKeyExit = await EncryptionKeyCommandRunner.Run(
    app.Services.GetService<Cratis.Chronicle.Storage.Compliance.IEncryptionKeyStoreUpgradeCheck>(),
    logger,
    encryptionKeyCommand,
    Console.Out,
    app.Services.GetService<Cratis.Chronicle.Storage.Compliance.IEncryptionKeyStoreMigrator>(),
    chronicleOptions.Compliance.Encryption.LegacyKeyHandling);
if (encryptionKeyExit is { } exitCode)
{
    return exitCode;
}

// State the certificate ring at every boot. A rotation is carried out by restarting nodes with a changed
// ring, so this is the record of what each node actually loaded - the thing that has to match across the
// cluster, and the thing a restore has to reproduce. (#3690)
var encryptionCertificateRing = app.Services.GetRequiredService<Cratis.Chronicle.Security.IEncryptionCertificateRing>().GetStatus();
if (encryptionCertificateRing.IsConfigured)
{
    logger.EncryptionCertificateRingLoaded(encryptionCertificateRing.Certificates.Count(), encryptionCertificateRing.ActiveKeyId);
    foreach (var entry in encryptionCertificateRing.Certificates)
    {
        logger.EncryptionCertificateInRing(entry.KeyId, entry.Role, entry.Subject, entry.NotAfter, entry.CertificatePath);
    }

    foreach (var expired in encryptionCertificateRing.Certificates.Where(_ => _.HasExpired))
    {
        logger.EncryptionCertificateInRingHasExpired(expired.KeyId, expired.NotAfter);
    }
}
else
{
    logger.EncryptionCertificateRingNotConfigured();
}

// Serve the Workbench under a configured prefix. UsePathBase strips the prefix when the reverse proxy passes it
// through and leaves the path alone when the proxy has already stripped it, so both kinds of proxy work. It is
// first so that nothing after it - the health port policy included - ever sees the prefix. (#4822)
var workbenchBasePath = WorkbenchBasePath.Normalize(chronicleOptions.Workbench.BasePath);
if (workbenchBasePath.Length > 0)
{
    app.UsePathBase(workbenchBasePath);
}

// Opt-in: when the dedicated health port is exclusive, nothing but the health endpoint is answered
// on it. This is registered first so no later middleware or endpoint - Workbench static files, the
// REST API, the OAuth flows, the fallback - ever observes such a request. The decision keys on
// HttpContext.Connection.LocalPort, the port the socket actually accepted the connection on, which
// no client can influence; Host and the X-Forwarded-* headers are all client-supplied and therefore
// spoofable. HealthOnlyPortPolicy owns the decision so it can be specified in isolation. (#3604)
app.Use(async (context, next) =>
{
    if (HealthOnlyPortPolicy.ShouldReject(chronicleOptions, context.Connection.LocalPort, context.Request.Path.Value))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }

    await next(context);
});

// The federation port serves the federation service and nothing else. (#5734)
app.Use(async (context, next) =>
{
    if (FederationPortPolicy.ShouldReject(chronicleOptions, context.Connection.LocalPort, context.Request.Path.Value))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }

    // The handshake accepts a connection without a certificate so that an enrollment can be redeemed, so a certificate is
    // required here, per route. Identity is decided by pin in the pull service and by chain and registry in the authority,
    // so this only checks that a certificate was presented.
    if (FederationPortPolicy.IsFederationPort(chronicleOptions, context.Connection.LocalPort)
        && FederationPortPolicy.RequiresClientCertificate(context.Request.Path.Value)
        && context.Connection.ClientCertificate is null)
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return;
    }

    // The handshake accepts any certificate, so a caller that was never a peer is turned away here, before its request is read and routed
    // by the event store and namespace it names. A peer this kernel knows is answered by the service, admitted or not.
    if (FederationPortPolicy.IsFederationPort(chronicleOptions, context.Connection.LocalPort)
        && FederationPortPolicy.IsPeerService(context.Request.Path.Value))
    {
        var decision = await context.RequestServices.GetRequiredService<FederationPeerGate>().Decide(context.Connection.ClientCertificate, context.Connection.RemoteIpAddress);
        if (decision != FederationPeerGateDecision.Known)
        {
            context.Response.StatusCode = decision == FederationPeerGateDecision.Throttled ? StatusCodes.Status429TooManyRequests : StatusCodes.Status403Forbidden;
            return;
        }
    }

    await next(context);
});

app.UseMiddleware<KernelStartupGate>();

// Accept the public scheme and client IP only from loopback or explicitly trusted reverse proxies.
// ASPNETCORE_FORWARDEDHEADERS_ENABLED inserts its own middleware first; use Chronicle's policy
// there and avoid inserting a second one that could consume another forwarded hop.
ForwardedHeadersTrust.Use(app, builder.Configuration);

app.UseRouting();

app.UseCratisArc();

// The Workbench UI is built once and reaches a deployment either embedded into
// Cratis.Chronicle.Workbench or as files in the web root next to the binary - see WorkbenchUI for
// why both exist. Serve whichever is present, and keep running without the UI when neither is:
// a Kernel-only deployment legitimately ships no Workbench.
var workbenchAssembly = typeof(WorkbenchWebApplicationBuilderExtensions).Assembly;
var workbenchFileProvider = WorkbenchUI.Resolve(
    WorkbenchUI.ResolveEmbedded(workbenchAssembly, $"{typeof(WorkbenchWebApplicationBuilderExtensions).Namespace}.Files"),
    app.Environment.WebRootFileProvider);
var serveWorkbench = chronicleOptions.Features.Workbench && chronicleOptions.Features.Api && workbenchFileProvider is not null;
if (chronicleOptions.Features.Workbench && workbenchFileProvider is null)
{
    logger.WorkbenchUINotAvailable(app.Environment.WebRootPath ?? "<not set>");
}

var workbenchStaticFileOptions = new StaticFileOptions();

// Map workbench static files BEFORE authentication so they are publicly accessible
if (serveWorkbench)
{
    workbenchFileProvider = WorkbenchBasePath.Apply(workbenchFileProvider!, workbenchBasePath);
    workbenchStaticFileOptions = new StaticFileOptions { FileProvider = workbenchFileProvider };
    app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = workbenchFileProvider });
    app.UseStaticFiles(workbenchStaticFileOptions);
}

// Add authentication and authorization middleware AFTER routing but BEFORE endpoints. With authentication off
// there are no schemes registered for UseAuthentication to resolve, and the fallback policy authorizes
// everything, so both are skipped rather than run against an empty stack.
if (chronicleOptions.Authentication.Enabled)
{
    app.UseMiddleware<GrpcAuthenticationMiddleware>();
    app.UseAuthentication();
    app.UseAuthorization();
    app.UseMiddleware<CookieAntiforgeryMiddleware>();
}

if (chronicleOptions.Features.Api)
{
    // Configure API endpoints but without calling UseRouting again (already called above)
    app.UseWebSockets();
    app.UseSwagger();
    app.UseSwaggerUI(WorkbenchApiExtensions.ConfigureSwaggerUI);
}

// Map Identity API endpoints for SPA authentication - MUST be before MapControllers. They are backed by the
// ASP.NET Identity stack, which is not registered when authentication is off.
if (chronicleOptions.Authentication.Enabled)
{
    app.MapGet("/.cratis/antiforgery", (HttpContext context, IAntiforgery antiforgery) =>
        new AntiforgeryTokenResponse(antiforgery.GetAndStoreTokens(context).RequestToken!));

    // Tells the Workbench how its users sign in and out, before it knows whether it has a session.
    app.MapGet("/.cratis/authentication", () => AuthenticationModeResponse.From(chronicleOptions.Authentication.Http)).AllowAnonymous();

    // With a trusted proxy authenticating HTTP callers, the Workbench's own password sign-in is not offered.
    if (!chronicleOptions.Authentication.Http.IsTrustedProxy)
    {
        IdentityEndpointAuthorization.Apply(app.MapGroup("/identity").MapIdentityApi<User>());
        app.MapPost("/identity/logout", async (SignInManager<User> signInManager) =>
        {
            await signInManager.SignOutAsync();
            return Results.Ok();
        });
    }
}
else
{
    // Explicitly advertise disabled request protection rather than making the Workbench guess from a 404.
    app.MapGet("/.cratis/antiforgery", () => Results.NoContent()).AllowAnonymous();
}

// Map controllers for API and OAuth
if (chronicleOptions.Features.Api || chronicleOptions.Features.OAuthAuthority)
{
    app.MapControllers();
}

app.UseMiddleware<UserIdentityMiddleware>();
app.MapGrpcServices();
app.MapFederationEnrollment();
app.MapCodeFirstGrpcReflectionService();
app.MapKernelHealthChecks(chronicleOptions.HealthCheckEndpoint);

// Lets a client-side load balancer (e.g. LeastConnectionsLoadBalancerStrategy) ask this silo how
// busy it is before deciding whether to connect to it - anonymous so it can be probed before the
// client has authenticated, matching the health check endpoint above.
app.MapGet(
    "/connections/count",
    async (IGrainFactory grainFactory, ILocalSiloDetails localSiloDetails) =>
        await grainFactory.GetConnectedClients(localSiloDetails.SiloAddress).GetConnectionCount())
    .AllowAnonymous();

// Reserves a connection slot ahead of the client actually connecting - see
// IConnectedClients.ReserveConnection for why. Anonymous for the same reason as the count above.
app.MapPost(
    "/connections/reserve",
    async (IGrainFactory grainFactory, ILocalSiloDetails localSiloDetails) =>
        await grainFactory.GetConnectedClients(localSiloDetails.SiloAddress).ReserveConnection())
    .AllowAnonymous();

// Where a certificate rotation stands: the ring this node loaded, and what the stored Data Protection keys
// still depend on. Authenticated, like everything that is not explicitly anonymous - it names key ids and
// certificate subjects, never key material. (#3690)
app.MapGet(
    "/diagnostics/encryption-certificates",
    (IEncryptionCertificateRotationDiagnostics diagnostics) => diagnostics.GetReport());

// Kernel state reset is exposed via the gRPC IServer.ResetKernelState operation, which
// only honours the call in DEVELOPMENT builds. See Cratis.Chronicle.Services.Host.Server.

// Map workbench fallback route AFTER API endpoints to avoid conflicts
if (serveWorkbench)
{
    app.MapFallbackToFile(WorkbenchUI.EntryPoint, workbenchStaticFileOptions).AllowAnonymous();
}

using var cancellationToken = new CancellationTokenSource();
Console.CancelKeyPress += (sender, eventArgs) =>
{
    logger?.ServerShuttingDown();
    Console.WriteLine("******* SHUTTING DOWN CHRONICLE SERVER *******");
    cancellationToken.Cancel();
    eventArgs.Cancel = true;
};

// Announced from ApplicationStarted, not from here. Kestrel binds during RunAsync, so logging it before the call
// made the message arrive around half a second before the port accepted anything - and entrypoint scripts, test
// fixtures and orchestrators that gate on this line would then connect to a socket that did not exist yet.
app.Lifetime.ApplicationStarted.Register(() => logger.ServerStarted(chronicleOptions.Port));

// Report what is still being counted while the logging pipeline is still there, so the counts are not lost at shutdown.
app.Lifetime.ApplicationStopped.Register(() => ReportUnobservedFailures(true));

// A failure to start is rethrown and reaches the unhandled exception handler above. Everything else is how the run
// ended, decided from the phase that failed and from whether the stop used up the host shutdown timeout. A shutdown
// signal (SIGTERM, Ctrl+C) that arrives while the host is still starting - e.g. Kestrel is still binding, or an
// ILifecycleParticipant is still running - is an orderly, requested stop (#3936).
var run = await KernelRun.RunAsync(app, cancellationToken.Token);
var processExitCode = KernelExit.CodeFor(run.Outcome, Environment.ExitCode);
switch (run.Outcome)
{
    case KernelRunOutcome.StopTimedOut:
        logger.ServerStopTimedOut(run.Failure, run.ShutdownTimeout, run.StopDuration, processExitCode);
        break;
    case KernelRunOutcome.StopFailed:
        logger.ServerStopFailed(run.Failure, processExitCode);
        break;
    case KernelRunOutcome.DisposeFailed:
        logger.ServerDisposeFailed(run.Failure, processExitCode);
        break;
    default:
        if (run.Outcome == KernelRunOutcome.StoppedDuringStartup)
        {
            logger.ServerShutdownDuringStartup();
        }

        if (processExitCode == 0)
        {
            logger.ServerStopped(processExitCode);
        }
        else
        {
            logger.ServerStoppedWithRequestedExitCode(processExitCode);
        }

        break;
}

// The console logger writes from a queue on a background thread; releasing the provider drains it, so the line
// above is not lost when the process ends. Anything logged after this falls back to the console.
logger = null;
await loggingServices.DisposeAsync();

return processExitCode;

void ReportUnobservedFailures(bool includeRunningWindows)
{
    var seconds = (int)unobservedFailures.Window.TotalSeconds;
    foreach (var failures in unobservedFailures.TakeEnded(includeRunningWindows))
    {
        if (logger is not null)
        {
            try
            {
                logger.UnobservedTaskExceptionsSuppressed(failures.Level, failures.Suppressed, failures.Exception.Name, failures.Category, seconds);
                continue;
            }
            catch (Exception loggingFailure)
            {
                Console.WriteLine(loggingFailure);
            }
        }

        Console.WriteLine($"{failures.Suppressed} more unobserved {failures.Exception.Name} task exceptions were counted but not written; owner: {failures.Category}");
    }
}

void ReleaseLogging()
{
    // Drains the queued log entries before the process ends. A failure here must not hide the crash being reported.
    try
    {
        loggingServices?.Dispose();
    }
    catch (Exception releaseFailure)
    {
        Console.WriteLine(releaseFailure);
    }
}

void LogCrash(Action<ILogger<Kernel>> log, Exception exception)
{
    if (logger is not null)
    {
        try
        {
            log(logger);

            return;
        }
        catch (Exception loggingFailure)
        {
            // A failure while routing the crash through the logging pipeline must not mask the
            // original exception - fall back to the console output below.
            Console.WriteLine(loggingFailure);
        }
    }

    Console.WriteLine("************ UNHANDLED PROCESS-LEVEL EXCEPTION ************");
    Console.WriteLine(exception);
}
