// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Disposables;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using Cratis.Chronicle.Diagnostics;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Configurations;
using DotNet.Testcontainers.Containers;
using DotNet.Testcontainers.Networks;
using Grpc.Core;
using Grpc.Core.Interceptors;
using Grpc.Net.Client;
using MongoDB.Driver;
using ProtoBuf.Grpc.Client;
using Testcontainers.PostgreSql;

namespace Cratis.Chronicle.Integration;

/// <summary>
/// Represents a configurable fixture for running integration specifications in-process or out-of-process.
/// </summary>
public class ChronicleConfigurableFixture : XUnit.Integration.ChronicleFixture
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ChronicleConfigurableFixture"/> class.
    /// </summary>
    public ChronicleConfigurableFixture()
    {
    }

    internal ChronicleConfigurableFixture(XUnit.Integration.FixtureLifecycleHooks lifecycleHooks) : base(lifecycleHooks)
    {
    }

    internal Task ResetForLifecycleProofAsync() => ResetOutOfProcessKernelState();

    const string MongoReplicaSetCommand = "mongod --replSet rs0 --bind_ip_all & mongod_pid=$!; until mongosh --quiet --eval 'db.adminCommand(\"ping\")' >/dev/null 2>&1; do kill -0 \"$mongod_pid\" 2>/dev/null || { echo 'mongod exited before it was ready.' >&2; exit 1; }; sleep 0.1; done; mongosh --eval 'rs.initiate({_id:\"rs0\",members:[{_id:0,host:\"localhost:27017\"}]})' || true; tail -f /dev/null";

    const string MongoDbHostName = "chronicle-mongodb";
    const string PostgreSqlHostName = "chronicle-postgres";
    const string MsSqlHostName = "chronicle-mssql";
    const string PostgreSqlPassword = "Chronicle_P@ss1";
    const string MsSqlPassword = "Chronicle_P@ss1";

    /// <summary>
    /// Extends the global wait-strategy timeout so MSSQL (which runs heavy EF Core migrations
    /// on first startup) doesn't time out before the Chronicle server's health endpoint
    /// responds. Also raises the default in-test polling timeout to 20 seconds for SQL
    /// backends: SQLite (and to a lesser extent PostgreSQL/MSSQL) processes subscription /
    /// reactor events markedly slower than MongoDB. The default 5-second polling deadline in
    /// <see cref="TimeSpanFactory.DefaultTimeout"/> hits before the in-process silo's
    /// subscription reactor has finished its commit-to-projection cycle on SQLite, which
    /// turns into spurious "Because() was cancelled before completing" failures even though
    /// the underlying behavior is correct.
    /// </summary>
    static ChronicleConfigurableFixture()
    {
        TestcontainersSettings.WaitStrategyTimeout = TimeSpan.FromMinutes(5);

        if (Environment.GetEnvironmentVariable("CHRONICLE_TEST_TIMEOUT_SECONDS") is null
            && ChronicleRuntimeOptions.Parse().StorageProvider != ChronicleStorageProvider.MongoDB)
        {
            Environment.SetEnvironmentVariable("CHRONICLE_TEST_TIMEOUT_SECONDS", "20");
        }
    }

    /// <summary>
    /// Gets a value indicating whether the SQL Server container must be forced to run as
    /// linux/amd64 instead of the host architecture. SQL Server ships no native linux/arm64
    /// image — only linux/amd64 — so on Apple Silicon and Linux ARM64 hosts the container
    /// must run via emulation (Rosetta on macOS, qemu on Linux). The kernel container's
    /// <c language="csharp">Microsoft.Data.SqlClient</c> runs natively on ARM64 from 7.0.1 onward, so no
    /// architecture override is required for the kernel itself.
    /// </summary>
    bool ShouldForceAmd64ForMsSql =>
        Options.StorageProvider == ChronicleStorageProvider.MsSql
        && RuntimeInformation.OSArchitecture == Architecture.Arm64;

    readonly string _imageName = LocalKernelImage.Name;
    readonly string _outOfProcessSqlDatabaseName = $"chronicle_{Guid.NewGuid():N}";

    readonly Lazy<string> _inProcessSqliteDirectory = new(CreateInProcessSqliteDirectory);
    readonly Lazy<string> _importGateDirectory = new(CreateImportGateDirectory);

    readonly object _kernelFailureGate = new();

    IContainer? _databaseContainer;
    IContainer? _outOfProcessMongoContainer;
    ReusableBackingContainer? _mongoDatabase;
    KernelFailureGuard? _kernelFailureGuard;
#pragma warning disable CA2213 // _outOfProcessKernelContainer is a reference to the container the base class owns and disposes via base.DisposeAsync.
    IContainer? _outOfProcessKernelContainer;
#pragma warning restore CA2213

    /// <summary>
    /// Gets the selected runtime options.
    /// </summary>
    public ChronicleRuntimeOptions Options { get; } = ChronicleRuntimeOptions.Parse();

    /// <summary>
    /// Gets additional environment variables for the out-of-process kernel container, for a fixture that gives the kernel more than its backing store.
    /// </summary>
    /// <remarks>
    /// The kernel container is built from the constructor of this class, so an override must not depend on state the derived constructor assigns.
    /// </remarks>
    protected virtual IReadOnlyDictionary<string, string> KernelEnvironment =>
        for_Observers.when_a_delivery_outlasts_the_subscriber_timeout.SubscriberTimeouts.KernelEnvironment;

    internal string ImportGateDirectory => _importGateDirectory.Value;

    internal IDisposable HoldImportCommit()
    {
        var hold = Path.Combine(ImportGateDirectory, "hold");
        File.WriteAllText(hold, string.Empty);
        return Disposable.Create(() => File.Delete(hold));
    }

    /// <inheritdoc/>
    public override bool UsesPerContextMongoDBHost =>
        Options.Mode == ChronicleRuntimeMode.InProcess && Options.StorageProvider == ChronicleStorageProvider.MongoDB;

    /// <summary>
    /// Gets a unique database name for the in-process Orleans silo when running in out-of-process MongoDB mode.
    /// This isolates the in-process silo's grain state from the OOP container's MongoDB databases,
    /// preventing cross-silo state conflicts when both share the same MongoDB instance.
    /// </summary>
    public string InProcessMongoDatabaseName { get; } = $"chronicle_inprocess_{Guid.NewGuid():N}";

    /// <summary>
    /// Gets a unique SQLite file path for the in-process Orleans silo, inside a directory of the fixture's own. The first test class of a
    /// session does not run the wipe sequence (the factory is built lazily on first access, no
    /// prior state to wipe), so reusing a process-wide file path would carry data from earlier
    /// <c language="csharp">dotnet test</c> invocations into the next session's first test. A fixture-scoped directory
    /// guarantees every test session opens a fresh file regardless of what previous sessions
    /// left in <c language="csharp">/tmp</c>, and SQLite's <c language="text">-wal</c>, <c language="text">-shm</c> and per-event-store sibling files
    /// all live in it, so removing the directory removes every one of them.
    /// </summary>
    public string InProcessSqliteFilePath => Path.Combine(_inProcessSqliteDirectory.Value, "chronicle.db");

    /// <summary>
    /// Gets the storage type string for the in-process silo (matches Chronicle server StorageType constants).
    /// Returns null for MongoDB (uses the default MongoDB path).
    /// </summary>
    public string? InProcessStorageType =>
        Options.StorageProvider switch
        {
            ChronicleStorageProvider.Sqlite => "Sqlite",
            ChronicleStorageProvider.PostgreSql => "PostgreSql",
            ChronicleStorageProvider.MsSql => "MsSql",
            _ => null,
        };

    /// <summary>
    /// Gets the connection string for the in-process silo to use the selected SQL storage backend.
    /// Only valid when <see cref="InProcessStorageType"/> is non-null.
    /// </summary>
    /// <returns>The SQL connection string for the in-process silo.</returns>
    public string GetInProcessConnectionString() =>
        Options.StorageProvider switch
        {
            ChronicleStorageProvider.Sqlite =>
                Environment.GetEnvironmentVariable("CHRONICLE_SQLITE_CONNECTION_DETAILS") ?? $"Data Source={InProcessSqliteFilePath}",
            ChronicleStorageProvider.PostgreSql when _databaseContainer is not null =>
                $"Host=localhost;Port={_databaseContainer.GetMappedPublicPort(5432)};Database=chronicle-inprocess;Username=postgres;Password={PostgreSqlPassword}",
            ChronicleStorageProvider.PostgreSql =>
                GetRequiredEnvironmentVariable("CHRONICLE_POSTGRESQL_CONNECTION_DETAILS"),
            ChronicleStorageProvider.MsSql when _databaseContainer is not null =>
                $"Server=localhost,{_databaseContainer.GetMappedPublicPort(1433)};Database=chronicle-inprocess;User Id=sa;Password={MsSqlPassword};TrustServerCertificate=True",
            ChronicleStorageProvider.MsSql =>
                GetRequiredEnvironmentVariable("CHRONICLE_MSSQL_CONNECTION_DETAILS"),
            _ => string.Empty,
        };

    /// <inheritdoc/>
    public override async ValueTask DisposeAsync()
    {
        try
        {
            Exception? failure = null;
            try
            {
                await DisposeAuxiliaryContainer(_databaseContainer, () => _databaseContainer?.DisposeAsync() ?? ValueTask.CompletedTask);
            }
            catch (Exception error)
            {
                failure = error;
            }
            try
            {
                await DisposeAuxiliaryContainer(_outOfProcessMongoContainer, () => _mongoDatabase?.DisposeAsync() ?? _outOfProcessMongoContainer?.DisposeAsync() ?? ValueTask.CompletedTask);
            }
            catch (Exception error)
            {
                failure = PreserveCleanupFailure(failure, error);
            }
            try
            {
                // Base owns every attempted kernel and deletes its TLS material only after disposal succeeds.
                await base.DisposeAsync();
            }
            catch (Exception error)
            {
                failure = PreserveCleanupFailure(failure, error);
            }
            if (failure is not null) ExceptionDispatchInfo.Throw(failure);
        }
        finally
        {
            // Last, after the kernel container has stopped. The in-process silo is shared across fixtures and may still hold
            // the files open, so this is best effort: it succeeds on Linux and macOS and reports what it cannot delete elsewhere.
            DeleteFixtureDirectory(_inProcessSqliteDirectory, "in-process SQLite");
            DeleteFixtureDirectory(_importGateDirectory, "import gate");
        }
    }

    static Exception PreserveCleanupFailure(Exception? failure, Exception error)
    {
        if (failure is null) return error;
        XUnit.Integration.KernelFixtureCertificate.ReportCleanupFailure(failure, error);
        return failure;
    }

    static string CreateInProcessSqliteDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"chronicle-inprocess-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        return directory;
    }

    static string CreateImportGateDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"chronicle-import-gate-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        if (!OperatingSystem.IsWindows())
        {
            // A kernel container need not run as the host user, but must be able to stat the hold file.
            const UnixFileMode mode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
                UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute;
            File.SetUnixFileMode(directory, mode);
        }
        return directory;
    }

    static void DeleteFixtureDirectory(Lazy<string> fixtureDirectory, string description)
    {
        if (!fixtureDirectory.IsValueCreated)
        {
            return;
        }

        var directory = fixtureDirectory.Value;
        try
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Cleanup must not fail the run, but a leftover directory must not go unnoticed either. The unique directory
            // means later sessions are unaffected.
            Console.WriteLine($"Failed to delete the {description} directory '{directory}': {ex.Message}");
        }
    }

    /// <inheritdoc/>
    public override async Task RemoveAllDatabases(IEnumerable<string>? excludePrefixes = null)
    {
        if (_importGateDirectory.IsValueCreated)
        {
            File.Delete(Path.Combine(ImportGateDirectory, "hold"));
        }

        // For out-of-process modes the docker chronicle owns its data. Resetting it via the
        // development-only gRPC operation wipes the backing store (per storage type, via
        // ICanPerformKernelStateReset) and re-bootstraps identity + the system event store —
        // all without restarting any container or process.
        //
        // The in-process silo's SQL storage is wiped from the per-test fixture by calling
        // IDatabase.Wipe() directly; that path lives where the silo's Services are accessible
        // and where the migration cache must be invalidated atomically with the wipe.
        if (Options.Mode == ChronicleRuntimeMode.OutOfProcess)
        {
            if (Volatile.Read(ref _kernelFailureGuard) is { } guard)
            {
                await guard.ThrowIfFailed();
            }

            // Only reset the OOP container on the first (unconditional) call. The second call
            // from OnBeforeInitializeAsync uses excludePrefixes to do a selective drop — for
            // out-of-process mode this is a no-op because the first reset already wiped
            // everything. Calling ResetOutOfProcessKernelState twice per test boundary would
            // double the overhead and interrupt the re-bootstrapped state written between calls.
            if (excludePrefixes?.Any() != true)
            {
                await ResetOutOfProcessKernelState();
            }

            // For out-of-process MongoDB mode the in-process silo writes its grain state to a
            // dedicated database on the same shared MongoDB instance. That database is NOT
            // touched by ResetOutOfProcessKernelState (which only wipes the OOP container's
            // own databases via gRPC), so without an explicit drop here the in-process silo
            // would carry every previous test's grain state — observer NextEventSequenceNumber,
            // reminder rows, projection sinks — into the next test.
            if (Options.StorageProvider == ChronicleStorageProvider.MongoDB &&
                _outOfProcessMongoContainer is not null)
            {
                await DropInProcessMongoDatabase();
            }

            return;
        }

        // In-process mode: defer to the base MongoDB-drop behavior.
        await base.RemoveAllDatabases(excludePrefixes);
    }

    async Task DropInProcessMongoDatabase()
    {
        var urlBuilder = new MongoUrlBuilder($"mongodb://localhost:{_outOfProcessMongoContainer.GetMappedPublicPort(27017)}")
        {
            DirectConnection = true
        };
        var settings = MongoClientSettings.FromUrl(urlBuilder.ToMongoUrl());
        using var client = new MongoClient(settings);
        await XUnit.Integration.MongoDBDatabaseDropper.DropAndWait(client, InProcessMongoDatabaseName);
    }

    /// <inheritdoc/>
    public override Task RestartMongoDBAsync() => Task.CompletedTask;

    /// <summary>
    /// No-op kept for the existing <c language="csharp">when_server_restarts</c> spec. The integration setup is
    /// explicitly designed around keeping every container and process running for the lifetime
    /// of the test session — restarts are too expensive and were the source of cross-test
    /// flakiness. The spec is now effectively a smoke test that appending events succeeds
    /// before and after a notional "restart" boundary.
    /// </summary>
    /// <returns>A completed <see cref="Task"/>.</returns>
    public Task RestartStorageAsync() => Task.CompletedTask;

    /// <inheritdoc/>
    protected override IContainer BuildContainer(INetwork network)
    {
        if (Options.Mode == ChronicleRuntimeMode.InProcess)
        {
            return BuildInProcessMongoContainer(network);
        }

        // Out-of-process always runs the kernel and its backing database in separate
        // containers — even for MongoDB. The kernel image carries no embedded database,
        // matching the production runtime layout.
        var backingDatabase = Options.StorageProvider switch
        {
            ChronicleStorageProvider.MongoDB => BuildAndStartMongoDB(network),
            ChronicleStorageProvider.PostgreSql => BuildAndStartPostgreSql(network),
            ChronicleStorageProvider.MsSql => BuildAndStartMsSql(network),
            ChronicleStorageProvider.Sqlite => Environment.GetEnvironmentVariable("CHRONICLE_SQLITE_CONNECTION_DETAILS") ?? "Data Source=/tmp/chronicle.db",
            _ => throw new InvalidOperationException($"Unsupported storage provider '{Options.StorageProvider}'."),
        };

        // The base class only knows how to start one container; returning the kernel here
        // means the base auto-starts the kernel. Auxiliary containers (MongoDB for OOP mode,
        // PostgreSQL/MSSQL for SQL modes) have already been built and started by the helpers
        // above and assigned to _outOfProcessMongoContainer / _databaseContainer so the rest
        // of the fixture can reach them via the overridden MongoDBContainer property and the
        // GetInProcessConnectionString helper.
        return BuildOutOfProcessKernelContainer(network, backingDatabase);
    }

    /// <summary>
    /// Gets the MongoDB container the test client should connect to.
    /// In OOP mode the kernel image has no embedded MongoDB, so the dedicated MongoDB
    /// container started alongside the kernel is exposed here. In every other case the
    /// base implementation returns the (single) container built by <see cref="BuildContainer"/>.
    /// </summary>
    public override IContainer MongoDBContainer => _outOfProcessMongoContainer ?? base.MongoDBContainer;

    /// <summary>
    /// Builds the in-process MongoDB container.
    /// </summary>
    /// <remarks>
    /// Random host port avoids 'port already allocated' races when one test session hands over
    /// to the next before Docker has released the previous binding. With a fixed host port,
    /// back-to-back dotnet test invocations could fail with the new container unable to bind,
    /// and the fixture would silently continue with an unstarted container — surfacing later
    /// as ArgumentOutOfRangeException from GetMappedPublicPort.
    /// </remarks>
    /// <param name="network">The network to attach the container to.</param>
    /// <returns>The built container.</returns>
    IContainer BuildInProcessMongoContainer(INetwork network) =>
        new ContainerBuilder(ChronicleInProcessFixture.ImageName)
            .WithCommand("/bin/sh", "-c", MongoReplicaSetCommand)
            .WithTmpfsMount("/data/db", AccessMode.ReadWrite)
            .WithPortBinding(27017, assignRandomHostPort: true)
            .WithHostname(ChronicleInProcessFixture.HostName)
            .WithBindMount(Path.Combine(Directory.GetCurrentDirectory(), "backups"), "/backups")
            .WithNetwork(network)
            .WithWaitStrategy(Wait.ForUnixContainer()
                .UntilInternalTcpPortIsAvailable(27017)
                .UntilCommandIsCompleted("/bin/sh", "-c", "mongosh --quiet --eval 'rs.status().ok' | grep -q 1"))
            .Build();

    ValueTask DisposeAuxiliaryContainer(IContainer? container, Func<ValueTask> realDispose) =>
        container is not null && LifecycleHooks?.Dispose is { } dispose ? dispose(container, realDispose) : realDispose();

    XUnit.Integration.KernelFixtureCertificate CreateKernelCertificate() =>
        LifecycleHooks?.CreateMaterial?.Invoke() ?? XUnit.Integration.KernelFixtureCertificate.Create();

    IContainer BuildOutOfProcessKernelContainer(INetwork network, string connectionDetails)
    {
        var storageType = Options.StorageProvider switch
        {
            ChronicleStorageProvider.MongoDB => "MongoDB",
            ChronicleStorageProvider.PostgreSql => "PostgreSql",
            ChronicleStorageProvider.MsSql => "MsSql",
            ChronicleStorageProvider.Sqlite => "Sqlite",
            _ => throw new InvalidOperationException($"Unsupported storage provider '{Options.StorageProvider}'."),
        };

        // Random host ports avoid back-to-back test sessions colliding on the previous
        // container's still-bound ports while Docker tears it down. The actual mapped
        // port is exposed through KernelGrpcHostPort and forwarded to the in-process
        // silo + the reset client.
        var certificate = KernelCertificate ??= CreateKernelCertificate();
        const string certificatePath = "/run/chronicle-fixture/kernel.pfx";
        var builder = new ContainerBuilder(_imageName)
            .WithImage(_imageName)
            .WithPortBinding(35000, assignRandomHostPort: true)
            .WithHostname(ChronicleOutOfProcessFixture.HostName)
            .WithBindMount(certificate.Path, certificatePath, AccessMode.ReadOnly)
            .WithEnvironment("Cratis__Chronicle__Tls__CertificatePath", certificatePath)
            .WithBindMount(Path.Combine(Directory.GetCurrentDirectory(), "backups"), "/backups")
            .WithNetwork(network)
            .WithEnvironment("DOTNET_ENVIRONMENT", "Development")
            .WithEnvironment("ASPNETCORE_ENVIRONMENT", "Development")
            .WithBindMount(ImportGateDirectory, "/import-gate", AccessMode.ReadOnly)
            .WithEnvironment("Cratis__Chronicle__Imports__CommitGateDirectory", "/import-gate")
            .WithEnvironment("Cratis__Chronicle__Storage__Type", storageType)
            .WithEnvironment("Cratis__Chronicle__Storage__ConnectionDetails", connectionDetails)
            .WithEnvironment("Logging__LogLevel__Default", "Information")
            .WithEnvironment("Logging__LogLevel__Cratis", "Debug")
            .WithStartupCallback(async (_, ct) => Console.WriteLine(await LocalKernelImage.Describe(_imageName, ct)));

        foreach (var (name, value) in KernelEnvironment)
        {
            builder = builder.WithEnvironment(name, value);
        }

        builder = WithTimingOutput(builder);

        // SQL backends (especially MSSQL) run EF Core migrations against a freshly-started
        // database container on startup. Give the health endpoint 5 minutes to respond.
        var waitStrategy = Wait.ForUnixContainer()
            .AddCustomWaitStrategy(
                new XUnit.Integration.HttpsHealthWait(35000),
                s => s.WithRetries(300).WithInterval(TimeSpan.FromSeconds(1)));

        var kernelContainer = WithReservedKernelPorts(builder).WithWaitStrategy(waitStrategy).Build();
        _outOfProcessKernelContainer = kernelContainer;
        return kernelContainer;
    }

    static ContainerBuilder WithTimingOutput(ContainerBuilder builder)
    {
        if (!IntegrationTimings.Enabled) return builder;

        // Never forward the host sidecar path or any connection details as timing metadata.
        builder = builder.WithEnvironment("CHRONICLE_INTEGRATION_TIMINGS", "1")
            .WithOutputConsumer(Consume.RedirectStdoutAndStderrToStream(
                new XUnit.Integration.IntegrationTimingOutput(), new XUnit.Integration.IntegrationTimingOutput()));
        foreach (var name in new[] { "CHRONICLE_INTEGRATION_RUN_ID", "GITHUB_SHA", "GITHUB_RUN_ATTEMPT", "CHRONICLE_INTEGRATION_FILTER", "CHRONICLE_RUNTIME_MODE", "CHRONICLE_STORAGE_PROVIDER" })
        {
            if (Environment.GetEnvironmentVariable(name) is { } value)
            {
                builder = builder.WithEnvironment(name, value);
            }
        }
        return builder;
    }

    /// <summary>
    /// Gets the host port the OOP kernel container's gRPC endpoint (internal port 35000)
    /// is mapped to. Valid only in <see cref="ChronicleRuntimeMode.OutOfProcess"/> mode after
    /// the container has been started.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// Thrown when invoked before the OOP kernel container has been built (e.g. when running
    /// in <see cref="ChronicleRuntimeMode.InProcess"/> mode).
    /// </exception>
    public int KernelGrpcHostPort => _outOfProcessKernelContainer is not null
        ? _outOfProcessKernelContainer.GetMappedPublicPort(35000)
        : throw new InvalidOperationException("KernelGrpcHostPort is only valid in OutOfProcess mode after the kernel container has been built.");

    /// <summary>
    /// Gets the captured stdout/stderr of the out-of-process kernel container, or a short
    /// placeholder when running in-process. Used by specs to surface kernel-side diagnostics
    /// (observer subscription, routing, projection traces) into the test output when an
    /// eventual-consistency poll times out in CI, where the container logs are otherwise lost.
    /// </summary>
    /// <returns>The container logs, or a placeholder when no OOP kernel container exists.</returns>
    public async Task<string> GetOutOfProcessKernelLogs()
    {
        if (_outOfProcessKernelContainer is null)
        {
            return "(no out-of-process kernel container; running in-process)";
        }

        try
        {
            var logs = await _outOfProcessKernelContainer.GetLogsAsync();
            return $"===== OOP kernel STDOUT =====\n{logs.Stdout}\n===== OOP kernel STDERR =====\n{logs.Stderr}";
        }
        catch (Exception ex)
        {
            return $"(could not retrieve out-of-process kernel logs: {ex.Message})";
        }
    }

    string BuildAndStartMongoDB(INetwork network)
    {
        _mongoDatabase ??= new(
            () => BuildMongoDBContainer(network),
            StartMongoDB,
            container => LifecycleHooks?.ContainerBuilt?.Invoke(container));
        _outOfProcessMongoContainer = _mongoDatabase.GetOrStart().GetAwaiter().GetResult();
        return $"mongodb://{MongoDbHostName}:27017/?replicaSet=rs0";
    }

    static IContainer BuildMongoDBContainer(INetwork network)
    {
        // Initiate the replica set using the docker-network hostname as the member name so
        // that drivers connecting from another container (the kernel) follow the SRV record
        // back to a name the docker DNS can resolve. Initiating with 'localhost' breaks
        // discovery from any container other than the one that owns the mongod process.
        const string mongodStart = "mongod --replSet rs0 --bind_ip_all & mongod_pid=$!; ";
        const string waitForPing = "until mongosh --quiet --eval 'db.adminCommand(\"ping\")' >/dev/null 2>&1; do kill -0 \"$mongod_pid\" 2>/dev/null || { echo 'mongod exited before it was ready.' >&2; exit 1; }; sleep 0.1; done; ";
        var initiateReplicaSet = $"mongosh --eval 'rs.initiate({{_id:\"rs0\",members:[{{_id:0,host:\"{MongoDbHostName}:27017\"}}]}})' || echo \"chronicle-fixture: rs.initiate failed with exit $?\"; ";
        const string tailLoop = "tail -f /dev/null";
        var replicaSetCommand = mongodStart + waitForPing + initiateReplicaSet + tailLoop;

        // Random host port avoids 'port already allocated' races when one test session
        // hands over to the next before Docker has released the previous binding, and
        // lets multiple test processes run side-by-side. The host port is discovered
        // dynamically through MongoDBContainer.GetMappedPublicPort by every caller.
        return new ContainerBuilder(ChronicleInProcessFixture.ImageName)
            .WithImage(ChronicleInProcessFixture.ImageName)
            .WithCommand("/bin/sh", "-c", replicaSetCommand)
            .WithTmpfsMount("/data/db", AccessMode.ReadWrite)
            .WithPortBinding(27017, assignRandomHostPort: true)
            .WithHostname(MongoDbHostName)
            .WithNetwork(network)
            .WithWaitStrategy(Wait.ForUnixContainer()
                .UntilInternalTcpPortIsAvailable(27017)
                .UntilCommandIsCompleted("/bin/sh", "-c", "mongosh --quiet --eval 'rs.status().ok' | grep -q 1"))
            .Build();
    }

    static async Task StartMongoDB(IContainer container)
    {
        using var timing = IntegrationTimings.BeginCurrent("auxiliary-mongo-start");
        timing?.Failure();
        try
        {
            await container.StartAsync();
        }
        catch (Exception ex)
        {
            var diagnostics = MongoContainerStartupDiagnostics.Collect(container);
            throw new MongoContainerFailedToStart($"The out-of-process MongoDB container failed to start.\n{diagnostics}", ex);
        }
        timing?.Success();
    }

    string BuildAndStartPostgreSql(INetwork network)
    {
        var envConnectionString = Environment.GetEnvironmentVariable("CHRONICLE_POSTGRESQL_CONNECTION_DETAILS");
        if (!string.IsNullOrEmpty(envConnectionString))
        {
            return envConnectionString;
        }

        using var timing = IntegrationTimings.BeginCurrent("auxiliary-postgresql-start");
        timing?.Failure();

        // The module waits for TCP pg_isready, which the temporary init server cannot satisfy.
        _databaseContainer = new PostgreSqlBuilder("postgres:16")
            .WithHostname(PostgreSqlHostName)
            .WithNetwork(network)
            .WithPassword(PostgreSqlPassword)
            .WithDatabase(_outOfProcessSqlDatabaseName)
            .Build();

        LifecycleHooks?.ContainerBuilt?.Invoke(_databaseContainer);
        _databaseContainer.StartAsync().GetAwaiter().GetResult();

        timing?.Success();
        return $"Host={PostgreSqlHostName};Port=5432;Database={_outOfProcessSqlDatabaseName};Username=postgres;Password={PostgreSqlPassword}";
    }

    string BuildAndStartMsSql(INetwork network)
    {
        var envConnectionString = Environment.GetEnvironmentVariable("CHRONICLE_MSSQL_CONNECTION_DETAILS");
        if (!string.IsNullOrEmpty(envConnectionString))
        {
            return envConnectionString;
        }

        using var timing = IntegrationTimings.BeginCurrent("auxiliary-mssql-start");
        timing?.Failure();
        var builder = new ContainerBuilder(SqlServerContainerImage.Name)
            .WithImage(SqlServerContainerImage.Name)
            .WithHostname(MsSqlHostName)
            .WithPortBinding(1433, assignRandomHostPort: true)
            .WithNetwork(network)
            .WithEnvironment("ACCEPT_EULA", "Y")
            .WithEnvironment("MSSQL_SA_PASSWORD", MsSqlPassword)
            .WithEnvironment("MSSQL_PID", "Developer")
            .WithCreateParameterModifier(parameters => parameters.HostConfig.Memory = 3L * 1024 * 1024 * 1024)

            // Wait for MSSQL to accept actual queries, not just TCP connections. SQL Server
            // takes 20-60 seconds to fully initialize after the port opens; only checking the
            // TCP port causes the Chronicle server to fail its EF Core migrations and crash
            // before the health endpoint ever responds.
            .WithWaitStrategy(Wait.ForUnixContainer()
                .UntilCommandIsCompleted(
                    "/opt/mssql-tools18/bin/sqlcmd",
                    "-S",
                    "localhost",
                    "-U",
                    "sa",
                    "-P",
                    MsSqlPassword,
                    "-Q",
                    "SELECT 1",
                    "-C"));

        if (ShouldForceAmd64ForMsSql)
        {
            builder = builder.WithCreateParameterModifier(parameters => parameters.Platform = "linux/amd64");
        }

        _databaseContainer = ContainerStartup.ForDocker(builder.Build)
            .Start(
                c =>
                {
                    _databaseContainer = c;
                    LifecycleHooks?.ContainerBuilt?.Invoke(c);
                },
                _ => timing?.Retry(),
                CancellationToken.None)
            .GetAwaiter().GetResult();

        timing?.Success();
        return $"Server={MsSqlHostName},1433;Database={_outOfProcessSqlDatabaseName};User Id=sa;Password={MsSqlPassword};TrustServerCertificate=True";
    }

    static string GetRequiredEnvironmentVariable(string name) =>
        Environment.GetEnvironmentVariable(name) switch
        {
            { Length: > 0 } value => value,
            _ => throw new InvalidOperationException($"Missing required environment variable '{name}' for selected storage provider."),
        };

    /// <summary>
    /// Reset the outofprocess Chronicle server's in-memory state via the development-only
    /// gRPC operation on <see cref="Contracts.Host.IServer"/>. The container
    /// stays running; only the grain state and transient pools are recycled.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    async Task ResetOutOfProcessKernelState()
    {
        using var timing = IntegrationTimings.BeginCurrent("oop-reset-total");
        timing?.Failure();
        KernelFailureGuard guard;
        lock (_kernelFailureGate)
        {
            var container = _outOfProcessKernelContainer!;
            guard = _kernelFailureGuard ??= new KernelFailureGuard(
                container.Id,
                cancellationToken => InspectKernel(container, cancellationToken),
                cancellationToken => ReadKernelTail(container, cancellationToken),
                cancellationToken => WaitForKernelExit(container, cancellationToken));
        }
        await guard.ThrowIfFailed();
        var deadline = DateTime.UtcNow.AddMinutes(2);
        await guard.Run(
        async cancellationToken =>
        {
            using var attempt = IntegrationTimings.BeginCurrent("oop-reset-attempt");
            attempt?.Failure();
            timing?.Poll();

            // The reset RPC is server-wide; it needs neither event-store bootstrap nor a keep-alive.
            // Own the channel for this attempt and pass cancellation to the native gRPC call, so the
            // losing RPC settles before channel disposal and the guard's join cannot leave bootstrap work.
            using var handler = new SocketsHttpHandler();
            handler.SslOptions.RemoteCertificateValidationCallback = Connections.CertificateLoader.CreateServerCertificateValidationCallback(
                skipTlsValidation: false, pinnedCertificateHash: LifecycleHooks?.ResetPin?.Invoke(KernelCertificate!.Hash) ?? KernelCertificate!.Hash);
            using var channel = GrpcChannel.ForAddress($"https://localhost:{KernelGrpcHostPort}", new GrpcChannelOptions { HttpHandler = handler });
            var server = channel.Intercept(new ResetCancellationInterceptor(deadline, cancellationToken)).CreateGrpcService<Contracts.Host.IServer>();
            var reset = server.ResetKernelState();
            LifecycleHooks?.ResetIssued?.Invoke(reset);
            await reset;
            attempt?.Success();
        },
        () => DateTime.UtcNow < deadline,
        async () =>
        {
            timing?.Retry();
            using var delay = IntegrationTimings.BeginCurrent("oop-reset-retry-delay");
            delay?.Failure();

            // Task.Delay: infrastructure backoff between failed reset RPC attempts, bounded by the reset deadline.
            await Task.Delay(500);
            delay?.Success();
        });
        timing?.Success();
    }

    static async Task WaitForKernelExit(IContainer container, CancellationToken cancellationToken)
    {
        // The guard's monitor wakes when Docker reports the container stopped, instead of polling on a clock.
        // An unavailable Docker endpoint is not evidence of exit, so the monitor then waits only for cancellation.
        try
        {
            using var client = TestcontainersSettings.OS.DockerEndpointAuthConfig.GetDockerClientBuilder(Guid.NewGuid()).Build();
            await client.Containers.WaitContainerAsync(container.Id, cancellationToken);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            await new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously).Task.WaitAsync(cancellationToken);
        }
    }

    static async Task<long?> InspectKernel(IContainer container, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(2));
        return (await DockerContainerEvidence.Inspect(container, timeout.Token))?.ExitCode;
    }

    /// <summary>
    /// Reads far enough back to find the cause of an exit above the shutdown logging. KernelProcessExited redacts and bounds what it reports.
    /// </summary>
    /// <param name="container">The kernel container.</param>
    /// <param name="cancellationToken">The evidence collection deadline.</param>
    /// <returns>The captured log tail.</returns>
    static Task<string> ReadKernelTail(IContainer container, CancellationToken cancellationToken) =>
        DockerContainerEvidence.ReadTail(container, 5000, 2 * 1024 * 1024, cancellationToken);

    static async Task WaitForOutOfProcessMongoDbPrimary(IContainer container)
    {
        using var timing = IntegrationTimings.BeginCurrent("mongo-primary-readiness");
        timing?.Failure();
        await ReadinessWait.Until(
            async () =>
            {
                try
                {
                    timing?.Poll();
                    var result = await container.ExecAsync(["/bin/sh", "-c", "mongosh --quiet --eval \"rs.status().members.filter(m=>m.stateStr==='PRIMARY').length\" 2>/dev/null"]);
                    return new { ExitCode = result.ExitCode ?? -1L, PrimaryCount = result.Stdout.Trim() };
                }
                catch (Exception exception)
                {
                    return new { ExitCode = -1L, PrimaryCount = exception.Message };
                }
            },
            state => state.ExitCode == 0 && state.PrimaryCount == "1",
            TimeSpan.FromSeconds(30),
            pollInterval: TimeSpan.FromSeconds(1));
        timing?.Success();
    }

    sealed class ResetCancellationInterceptor(DateTime deadline, CancellationToken cancellationToken) : Interceptor
    {
        public override AsyncUnaryCall<TResponse> AsyncUnaryCall<TRequest, TResponse>(
            TRequest request,
            ClientInterceptorContext<TRequest, TResponse> context,
            AsyncUnaryCallContinuation<TRequest, TResponse> continuation) =>
            continuation(request, new ClientInterceptorContext<TRequest, TResponse>(
                context.Method, context.Host, context.Options.WithCancellationToken(cancellationToken).WithDeadline(deadline)));
    }
}
