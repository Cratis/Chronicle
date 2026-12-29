// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Arc.EntityFrameworkCore.Concepts;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Storage.Sql.Diagnostics;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Cratis.Chronicle.Storage.Sql.Sinks;

/// <summary>
/// Provides a PostgreSQL database for SQL sink integration specs.
/// </summary>
public sealed class PostgreSqlFixture : IAsyncLifetime
{
    const int Port = 5432;
    static readonly TimeSpan _dropTimeout = TimeSpan.FromSeconds(30);
    static readonly TimeSpan _queryTimeout = TimeSpan.FromSeconds(10);
    readonly ConcurrentDictionary<Type, Lazy<Task<string>>> _templates = new();
#pragma warning disable CA2213 // DisposeAsync disposes the container through Timings.Run, which the analyzer cannot follow.
    IContainer _container;
#pragma warning restore CA2213
    NpgsqlDataSource _adminDataSource;
    SqlCommandTimings? _commandTimings;

    internal IntegrationTimings Timings { get; } = new(nameof(PostgreSqlFixture), "sql-specs", "postgresql");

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

    /// <summary>
    /// Gets the connection string for the container.
    /// </summary>
    public string ConnectionString => $"Host=localhost;Port={_container.GetMappedPublicPort(Port)};Database=chronicle;Username=postgres;Password=postgres";

    /// <summary>
    /// Creates a database of its own in the container, for a specification that must not share state.
    /// </summary>
    /// <returns>The connection string for the new database.</returns>
    public async Task<string> CreateDatabase()
    {
        var name = $"spec_{Guid.NewGuid():N}";
        await Timings.Run("sql-database-create", () => Execute($"CREATE DATABASE \"{name}\""));
        return new NpgsqlConnectionStringBuilder(ConnectionString) { Database = name }.ToString();
    }

    /// <summary>
    /// Creates an isolated database from a template migrated once for the context type.
    /// </summary>
    /// <typeparam name="TContext">The context type, constructed with its typed database options.</typeparam>
    /// <returns>The connection string for the new database.</returns>
    public async Task<string> CreateMigratedDatabase<TContext>()
        where TContext : DbContext
    {
        var template = await _templates.GetOrAdd(typeof(TContext), static (_, fixture) => new Lazy<Task<string>>(fixture.MigrateTemplate<TContext>), this).Value;
        var name = $"spec_{Guid.NewGuid():N}";
        await Timings.Run("sql-template-clone", () => Execute($"CREATE DATABASE \"{name}\" TEMPLATE \"{template}\""));
        return new NpgsqlConnectionStringBuilder(ConnectionString) { Database = name }.ToString();
    }

    /// <summary>
    /// Drops a specification database, closing any connection still open to it.
    /// </summary>
    /// <param name="connectionString">The connection string returned when the database was created.</param>
    /// <returns>Awaitable task.</returns>
    public Task DropDatabase(string connectionString) => DropDatabase(connectionString, _dropTimeout);

    /// <summary>
    /// Drops a specification database with a specific limit for each attempt.
    /// </summary>
    /// <param name="connectionString">The connection string returned when the database was created.</param>
    /// <param name="attemptTimeout">How long one attempt may take.</param>
    /// <returns>Awaitable task.</returns>
    internal async Task DropDatabase(string connectionString, TimeSpan attemptTimeout)
    {
        await using (var connection = new NpgsqlConnection(connectionString))
        {
            NpgsqlConnection.ClearPool(connection);
        }

        var name = new NpgsqlConnectionStringBuilder(connectionString).Database!;
        Task Force() => Execute($"DROP DATABASE IF EXISTS \"{name}\" WITH (FORCE)", attemptTimeout);
        var drop = new DatabaseDrop(Classify, () => Exists(name), () => DescribeSessionsUsing(name));
        await Timings.Run("sql-database-drop", () => drop.Run(name, [Force, Force, Force]));
    }

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        // The isolated test container is disposable; durability is not part of these contracts.
        _container = new ContainerBuilder("postgres:16-alpine")
            .WithEnvironment("POSTGRES_PASSWORD", "postgres")
            .WithEnvironment("POSTGRES_DB", "chronicle")
            .WithCommand("postgres", "-c", "fsync=off", "-c", "synchronous_commit=off", "-c", "full_page_writes=off", "-c", "max_connections=200")
            .WithTmpfsMount("/var/lib/postgresql/data")
            .WithPortBinding(Port, assignRandomHostPort: true)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilCommandIsCompleted("pg_isready", "-h", "127.0.0.1", "-U", "postgres", "-d", "chronicle"))
            .Build();
        await Timings.Run("sql-container-start", () => _container.StartAsync());
        _adminDataSource = NpgsqlDataSource.Create(ConnectionString);
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        try
        {
            if (_adminDataSource is not null)
            {
                await _adminDataSource.DisposeAsync();
            }
        }
        finally
        {
            try
            {
                if (_container is not null)
                {
                    await Timings.Run("sql-container-disposal", () => _container.DisposeAsync().AsTask());
                }
            }
            finally
            {
                _commandTimings?.Dispose();
                Timings.Complete();
            }
        }
    }

    static DatabaseDropFailure Classify(Exception exception) => exception switch
    {
        PostgresException { SqlState: PostgresErrorCodes.ObjectInUse } => DatabaseDropFailure.InUse,
        NpgsqlException { InnerException: TimeoutException } => DatabaseDropFailure.TimedOut,
        _ => DatabaseDropFailure.Permanent
    };

    async Task<string> MigrateTemplate<TContext>()
        where TContext : DbContext
    {
        var connectionString = await CreateDatabase();
        var options = new DbContextOptionsBuilder<TContext>()
            .UseNpgsql(connectionString)
            .AddConceptAsSupport().WithoutServiceProviderCaching()
            .Options;
        await using (var context = Timings.Measure("ef-context-construction", () => Track((TContext)Activator.CreateInstance(typeof(TContext), options)!)))
        {
            await Timings.Run("ef-migration", () => context.Database.MigrateAsync());
        }

        // Closing the context returns its connection to the pool; PostgreSQL cannot copy an open template.
        await using var connection = new NpgsqlConnection(connectionString);
        NpgsqlConnection.ClearPool(connection);
        return new NpgsqlConnectionStringBuilder(connectionString).Database!;
    }

    async Task<bool> Exists(string name) =>
        await Query("SELECT 1 FROM pg_database WHERE datname = @name", name) is not null;

    async Task<string> DescribeSessionsUsing(string name) =>
        await Query(
            """
            SELECT string_agg(format('session %s (%s, waiting for %s, last statement %s)', a.pid, a.state, coalesce(a.wait_event, 'nothing'), left(a.query, 100)), '; ')
            FROM pg_stat_activity a
            WHERE a.pid <> pg_backend_pid()
              AND (a.datname = @name OR a.pid IN (
                SELECT l.pid FROM pg_locks l
                JOIN pg_database d ON d.oid = l.objid
                WHERE l.locktype = 'object' AND l.classid = 'pg_database'::regclass AND l.granted AND d.datname = @name))
            """,
            name) as string ?? string.Empty;

    async Task<object?> Query(string sql, string name)
    {
        await using var command = _adminDataSource.CreateCommand(sql);
        command.CommandTimeout = (int)_queryTimeout.TotalSeconds;
        command.Parameters.AddWithValue(nameof(name), name);
        return await command.ExecuteScalarAsync();
    }

    async Task Execute(string sql, TimeSpan? timeout = null)
    {
        await using var command = _adminDataSource.CreateCommand(sql);
        if (timeout is not null)
        {
            command.CommandTimeout = (int)timeout.Value.TotalSeconds;
        }
        await command.ExecuteNonQueryAsync();
    }
}
