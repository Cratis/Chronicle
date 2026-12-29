// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Threading.Channels;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Integration;
using Cratis.Chronicle.Storage.Sql.Diagnostics;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.Sinks;

/// <summary>
/// Provides isolated SQL Server databases for replay promotion specs.
/// </summary>
public sealed class SqlServerFixture : IAsyncLifetime
{
    const int Port = 1433;
    const int DatabaseInUse = 3702;
    const int SessionNotActive = 6106;
    const int TimeoutExpired = -2;
    const string SessionsUsingTheDatabase = "(s.database_id = DB_ID(@name) OR s.session_id IN (SELECT request_session_id FROM sys.dm_tran_locks WHERE resource_type = 'DATABASE' AND resource_database_id = DB_ID(@name)))";
    static readonly TimeSpan _dropTimeout = TimeSpan.FromSeconds(30);
    static readonly TimeSpan _queryTimeout = TimeSpan.FromSeconds(10);
    static readonly TimeSpan _prefetchTimeout = TimeSpan.FromSeconds(60);
    static readonly TimeSpan _workerStopTimeout = TimeSpan.FromSeconds(15);
    const string Password = "Chronicle4476!Test";
    readonly Channel<(string? Name, TaskCompletionSource? Flush)> _drops = Channel.CreateUnbounded<(string? Name, TaskCompletionSource? Flush)>(new() { SingleReader = true });
    readonly Channel<string> _ready = Channel.CreateBounded<string>(2);
    readonly CancellationTokenSource _stop = new();
#pragma warning disable CA2213 // DisposeAsync disposes the container through Timings.Run, which the analyzer cannot follow.
    IContainer _container;
#pragma warning restore CA2213
    SqlCommandTimings? _commandTimings;
    Task _dropWorker = Task.CompletedTask;
    Task _producer = Task.CompletedTask;
    int _dropFallbacks;
    int _dropFailures;

    internal IntegrationTimings Timings { get; } = new(nameof(SqlServerFixture), "sql-specs", "mssql");

    internal T Track<T>(T context)
        where T : DbContext
    {
        if (!IntegrationTimings.Enabled) return context;
        if (_commandTimings is null)
        {
            _commandTimings = new(Timings);
            _commandTimings.Start();
        }
        return _commandTimings.Track(context);
    }

    string ConnectionString => $"Server=127.0.0.1,{_container.GetMappedPublicPort(Port)};Database=master;User Id=sa;Password={Password};TrustServerCertificate=true";

    /// <summary>
    /// Creates a database owned by one specification.
    /// </summary>
    /// <returns>The database connection string.</returns>
    public async Task<string> CreateDatabase()
    {
        var name = string.Empty;
        await Timings.Run("sql-database-wait", async () => name = await TakePrefetched());
        return new SqlConnectionStringBuilder(ConnectionString) { InitialCatalog = name }.ConnectionString;
    }

    /// <summary>
    /// Drops a specification's database, completing only after deletion and propagating any failure.
    /// </summary>
    /// <param name="connectionString">The connection string returned by <see cref="CreateDatabase"/>.</param>
    /// <returns>A task that completes after the database is dropped.</returns>
    public Task DropDatabase(string connectionString) => DropDatabase(connectionString, _dropTimeout);

    /// <summary>
    /// Drops a specification's database with a specific limit for each attempt.
    /// </summary>
    /// <param name="connectionString">The connection string returned by <see cref="CreateDatabase"/>.</param>
    /// <param name="attemptTimeout">How long one attempt may take.</param>
    /// <returns>A task that completes after the database is dropped.</returns>
    internal Task DropDatabase(string connectionString, TimeSpan attemptTimeout)
    {
        var name = new SqlConnectionStringBuilder(connectionString).InitialCatalog;
        return Timings.Run("sql-database-drop", () => Drop(name, attemptTimeout));
    }

    /// <summary>
    /// Queues teardown without waiting for deletion. Failures are logged; pending drops are discarded on disposal.
    /// </summary>
    /// <param name="connectionString">The connection string returned by <see cref="CreateDatabase"/>.</param>
    /// <returns>Awaitable task.</returns>
    public Task QueueDatabaseDrop(string connectionString)
    {
        var name = new SqlConnectionStringBuilder(connectionString).InitialCatalog;
        _drops.Writer.TryWrite((name, null));
        return Task.CompletedTask;
    }

    /// <summary>
    /// Completes when every drop queued before the call has finished.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    internal Task FlushDrops()
    {
        var flush = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!_drops.Writer.TryWrite((null, flush)))
        {
            flush.TrySetResult();
        }
        return flush.Task;
    }

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        var builder = new ContainerBuilder(SqlServerContainerImage.Name)
            .WithEnvironment("ACCEPT_EULA", "Y")
            .WithEnvironment("MSSQL_SA_PASSWORD", Password)
            .WithPortBinding(Port, assignRandomHostPort: true)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilCommandIsCompleted(
                ["/opt/mssql-tools18/bin/sqlcmd", "-C", "-S", "tcp:127.0.0.1,1433", "-U", "sa", "-P", Password, "-l", "3", "-Q", "SELECT 1"],
                wait => wait.WithTimeout(TimeSpan.FromSeconds(90))));
        await Timings.Run("sql-container-start", async () =>
            _container = await ContainerStartup.ForDocker(builder.Build).Start(c => _container = c, null, CancellationToken.None));

        // New databases inherit model's options. Only crash durability changes, and the spec container is never crashed.
        await Timings.Run("sql-model-durability", () => Execute("ALTER DATABASE model SET DELAYED_DURABILITY = FORCED"));
        _dropWorker = StartDetached(RunDrops);
        _producer = StartDetached(ProduceDatabases);
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        var stopped = false;
        try
        {
            _drops.Writer.TryComplete();
            _ready.Writer.TryComplete();
            await Timings.Run("sql-workers-stop", async () => stopped = await StopWorkers());

            await Console.Error.WriteLineAsync($"SqlServerFixture background drops: fallbacks={_dropFallbacks}, failures={_dropFailures}");
            if (_container is not null)
            {
                await Timings.Run("sql-container-disposal", () => _container.DisposeAsync().AsTask());
            }
        }
        finally
        {
            _commandTimings?.Dispose();

            // After a timeout, leave the token source alive until process exit so workers can still read its token.
            if (stopped)
            {
                _stop.Dispose();
            }

            Timings.Complete();
        }
    }

    /// <summary>
    /// Runs work detached from the caller's execution context so the worker's timing phases are not parented to whichever spec phase is current.
    /// </summary>
    /// <param name="work">The work to run.</param>
    /// <returns>The running task.</returns>
    static Task StartDetached(Func<Task> work)
    {
        Task task;
        using (ExecutionContext.SuppressFlow())
        {
            task = Task.Run(work);
        }

        return task;
    }

    async Task<bool> StopWorkers()
    {
        try
        {
            await Task.WhenAll(_stop.CancelAsync(), _dropWorker, _producer).WaitAsync(_workerStopTimeout);
        }
        catch (TimeoutException)
        {
            await Console.Error.WriteLineAsync($"SqlServerFixture workers did not stop within {_workerStopTimeout.TotalSeconds} s (producer={_producer.Status}, drops={_dropWorker.Status}); disposing the container anyway.");
            return false;
        }
        catch (OperationCanceledException)
        {
            // Cancelled on purpose; the container is discarded with whatever was still queued.
        }

        return true;
    }

    async Task<string> TakePrefetched()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
        timeout.CancelAfter(_prefetchTimeout);
        try
        {
            return await _ready.Reader.ReadAsync(timeout.Token);
        }
        catch (OperationCanceledException) when (!_stop.IsCancellationRequested)
        {
            throw new TimeoutException($"No prefetched SQL Server database became ready within {_prefetchTimeout.TotalSeconds} seconds; the producer task is {_producer.Status}.");
        }
    }

    async Task ProduceDatabases()
    {
        try
        {
            while (!_stop.IsCancellationRequested)
            {
                var name = $"spec_{Guid.NewGuid():N}";
                await Timings.Run("sql-database-create", () => Execute($"CREATE DATABASE [{name}]", cancellationToken: _stop.Token));
                await _ready.Writer.WriteAsync(name, _stop.Token);
            }
        }
        catch (Exception) when (_stop.IsCancellationRequested)
        {
            // Disposing; prefetched databases are discarded together with the container.
        }
        catch (Exception ex)
        {
            // Faults the next CreateDatabase so specs fail loudly instead of waiting for a database that never comes.
            _ready.Writer.TryComplete(ex);
        }
    }

    async Task RunDrops()
    {
        try
        {
            await foreach (var (name, flush) in _drops.Reader.ReadAllAsync(_stop.Token))
            {
                if (flush is not null)
                {
                    flush.TrySetResult();
                    continue;
                }

                try
                {
                    await Timings.Run("sql-database-drop-background", () => Drop(name!, _dropTimeout));
                }
                catch (Exception ex) when (!_stop.IsCancellationRequested)
                {
                    Interlocked.Increment(ref _dropFailures);
                    await Console.Error.WriteLineAsync($"SqlServerFixture could not drop '{name}': {ex.Message}");
                }
            }
        }
        catch (Exception) when (_stop.IsCancellationRequested)
        {
            // Disposing; remaining drops are discarded together with the container.
        }
    }

    static DatabaseDropFailure Classify(Exception exception) => (exception as SqlException)?.Number switch
    {
        DatabaseInUse or SessionNotActive => DatabaseDropFailure.InUse,
        TimeoutExpired => DatabaseDropFailure.TimedOut,
        _ => DatabaseDropFailure.Permanent
    };

    Task Drop(string name, TimeSpan attemptTimeout)
    {
        var escaped = name.Replace("]", "]]", StringComparison.Ordinal);

        // Evicts only this database's sessions on the server, so unrelated pools stay warm. The name is unique per specification.
        // A session can end between the lookup and its KILL, and SQL Server reuses the id of an ended session for the next connection
        // that opens, which may belong to another specification. Each KILL therefore re-checks the id against the login time seen
        // by the lookup, ignores its own failure, and DROP still runs.
        var sql = $"DECLARE @k nvarchar(max) = N''; SELECT @k += N'BEGIN TRY IF EXISTS (SELECT 1 FROM sys.dm_exec_sessions WHERE session_id = ' + CAST(s.session_id AS nvarchar(10)) + N' AND login_time = ''' + CONVERT(nvarchar(30), s.login_time, 126) + N''') KILL ' + CAST(s.session_id AS nvarchar(10)) + N'; END TRY BEGIN CATCH END CATCH;' FROM sys.dm_exec_sessions s WHERE s.session_id <> @@SPID AND {SessionsUsingTheDatabase}; EXEC (@k); DROP DATABASE [{escaped}]";
        Task Evict() => Execute(sql, name, attemptTimeout, _stop.Token);

        // A connection outside the pool is still open; SINGLE_USER ... ROLLBACK IMMEDIATE evicts it, at a cost of seconds.
        Task ForceSingleUser()
        {
            Interlocked.Increment(ref _dropFallbacks);
            return Execute($"ALTER DATABASE [{escaped}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{escaped}]", timeout: attemptTimeout, cancellationToken: _stop.Token);
        }

        return new DatabaseDrop(Classify, () => Exists(name), () => DescribeSessionsUsing(name)).Run(name, [Evict, Evict, ForceSingleUser], _stop.Token);
    }

    async Task<bool> Exists(string name) =>
        await Query("SELECT CAST(DB_ID(@name) AS int)", name) is int;

    async Task<string> DescribeSessionsUsing(string name) =>
        await Query(
            $"SELECT STRING_AGG(CONCAT(N'session ', s.session_id, N' (', s.status, N', ', s.open_transaction_count, N' open transactions, command ', ISNULL(r.command, N'none'), N', waiting for ', ISNULL(r.wait_type, N'nothing'), N')'), N'; ') FROM sys.dm_exec_sessions s LEFT JOIN sys.dm_exec_requests r ON r.session_id = s.session_id WHERE s.session_id <> @@SPID AND {SessionsUsingTheDatabase}",
            name) as string ?? string.Empty;

    async Task<object?> Query(string sql, string name)
    {
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync(_stop.Token);
        await using var command = connection.CreateCommand();
#pragma warning disable CA2100 // Fixed text; the database name is a parameter.
        command.CommandText = sql;
#pragma warning restore CA2100
        command.CommandTimeout = (int)_queryTimeout.TotalSeconds;
        command.Parameters.Add(new SqlParameter("@name", name));
        return await command.ExecuteScalarAsync(_stop.Token);
    }

    async Task Execute(string sql, string? name = null, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
    {
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
#pragma warning disable CA2100 // Only fixture-owned database identifiers, delimited and escaped by the callers.
        command.CommandText = sql;
#pragma warning restore CA2100
        if (timeout is not null)
        {
            command.CommandTimeout = (int)timeout.Value.TotalSeconds;
        }
        if (name is not null)
        {
            command.Parameters.Add(new SqlParameter("@name", name));
        }
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
