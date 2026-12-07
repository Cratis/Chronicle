// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Connections;
using Cratis.Arc.EntityFrameworkCore;
using Cratis.Arc.EntityFrameworkCore.Concepts;
using Cratis.Arc.EntityFrameworkCore.Connections;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Projections.Generations.Enablement;
using Cratis.Chronicle.Storage.Sql.Cluster;
using Cratis.Chronicle.Storage.Sql.Connections;
using Cratis.Chronicle.Storage.Sql.EventStores;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace Cratis.Chronicle.Storage.Sql;

/// <content>
/// Reads generation metadata without provisioning, migration, or SQLite write pragmas.
/// </content>
public partial class Database
{
    /// <inheritdoc/>
    public Task<IReadOnlyDictionary<EventStoreName, GenerationFloor>> ReadGenerationFloors() => ReadGenerationFloors(CancellationToken.None);

    /// <inheritdoc/>
    /// <remarks>
    /// Runs during startup admission, before any retrying context exists. The whole read is retried on transient failures,
    /// because the read contexts only retry what EF Core classifies as transient, which excludes SQL Server timeouts.
    /// </remarks>
    public Task<IReadOnlyDictionary<EventStoreName, GenerationFloor>> ReadGenerationFloors(CancellationToken cancellationToken) =>
        SqlConnectionOpenRetry.Read(ReadGenerationFloorsOnce, cancellationToken: cancellationToken);

    /// <summary>
    /// Builds read-only options for generation floor discovery, including the configured authentication provider.
    /// </summary>
    /// <param name="target">The resolved database target.</param>
    /// <typeparam name="T">The database context type.</typeparam>
    /// <returns>The configured context options.</returns>
    internal DbContextOptions<T> ReadOptions<T>(SqlTarget target)
        where T : DbContext
    {
        var builder = new DbContextOptionsBuilder<T>();
        var connectionString = target.ConnectionString.GetDatabaseType() == DatabaseType.Sqlite
            ? new SqliteConnectionStringBuilder(target.ConnectionString) { Mode = SqliteOpenMode.ReadOnly }.ConnectionString
            : target.ConnectionString;
        builder.UseDatabaseFromConnectionString(connectionString).UseApplicationServiceProvider(serviceProvider).AddConceptAsSupport();

        // Native Entra authentication supplies the password from the data source, the same way BuildOptions does.
        var entra = connectionString.GetDatabaseType() == DatabaseType.PostgreSql ? _resolution.PostgreSqlEntra : null;
        if (entra is not null)
        {
            builder.UseNpgsql(connectionString, _ => _.ConfigureDataSource(entra.Configure));
        }

        if (target.Request is not null && entra is null)
        {
            builder.AddInterceptors(new ResolvedIdentityInterceptor(_resolution.Resolver, target.Request));
        }

        // Nodes starting together provision the same databases. SQL Server refuses the login (18456) to a database that
        // another node has only just created and is still bringing online, and the read must not fail node startup over it.
        if (connectionString.GetDatabaseType() == DatabaseType.SqlServer)
        {
            builder.UseSqlServer(connectionString, _ => _.EnableRetryOnFailure(MaxRetryCount, _maxRetryDelay, [ConnectionResolutionInterceptor.SqlServerLoginFailed]));
        }

        return builder.Options;
    }

    static bool MissingGenerationTable(Exception error) => error switch
    {
        PostgresException postgres => postgres.SqlState == PostgresErrorCodes.UndefinedTable,
        SqlException sql => sql.Number == 208,
        SqliteException sqlite => sqlite.SqliteErrorCode == 1 && sqlite.Message.Contains("no such table", StringComparison.Ordinal),
        _ => false
    };

    async Task<IReadOnlyDictionary<EventStoreName, GenerationFloor>> ReadGenerationFloorsOnce(CancellationToken cancellationToken)
    {
        var result = new Dictionary<EventStoreName, GenerationFloor>();
        foreach (var pair in await GenerationStoreTargets(cancellationToken))
        {
            var target = pair.Value;

            // Disposed by the await using declaration; the analyzer does not track it through the async probe.
#pragma warning disable CA2000
            await using var probe = new EventStoreDbContext(ReadOptions<EventStoreDbContext>(target));
#pragma warning restore CA2000
            if (!await probe.GetService<IRelationalDatabaseCreator>().ExistsAsync(cancellationToken))
            {
                continue;
            }

            // DbContext ownership transfers to DbContextScope, which disposes it.
#pragma warning disable CA2000
            var floorStorage = new EventStores.Generations.GenerationFloorStorage(() => Task.FromResult(new DbContextScope<EventStoreDbContext>(new(ReadOptions<EventStoreDbContext>(target)), static () => { })));
#pragma warning restore CA2000
            try
            {
                if (await floorStorage.Get(cancellationToken) is { } floor)
                {
                    result.Add(pair.Key, floor);
                }
            }
            catch (Exception error) when (MissingGenerationTable(error))
            {
                // A legacy database without the floor table imposes no generation requirement.
            }
        }
        return result;
    }

    async Task<Dictionary<EventStoreName, SqlTarget>> GenerationStoreTargets(CancellationToken cancellationToken)
    {
        var result = new Dictionary<EventStoreName, SqlTarget>();

        // Target resolution is shared with other callers, so admission stops waiting on cancellation rather than cancelling it.
        var clusterTarget = await Target(DatabaseIdentity.Cluster, ConnectionPurpose.Runtime).WaitAsync(cancellationToken);
        await using var cluster = new ClusterDbContext(ReadOptions<ClusterDbContext>(clusterTarget));
        if (await cluster.GetService<IRelationalDatabaseCreator>().ExistsAsync(cancellationToken))
        {
            try
            {
                foreach (var binding in await cluster.DatabaseNames.AsNoTracking().Where(row => row.Kind == DatabaseKind.EventStore).ToArrayAsync(cancellationToken))
                {
                    result[new(binding.EventStore)] = await GenerationTarget(binding.Identity, binding.PhysicalName).WaitAsync(cancellationToken);
                }
            }
            catch (Exception error) when (MissingGenerationTable(error))
            {
                // Pre-binding installations have no advanced floors outside their existing registry.
            }
            if (!UsesBindings)
            {
                try
                {
                    foreach (var store in await cluster.EventStores.AsNoTracking().ToArrayAsync(cancellationToken))
                    {
                        result[new(store.Name)] = await Target(DatabaseIdentity.Store(store.Name), ConnectionPurpose.Runtime).WaitAsync(cancellationToken);
                    }
                }
                catch (Exception error) when (MissingGenerationTable(error))
                {
                    // A fresh cluster has no registry yet.
                }
            }
        }
        if (clusterTarget.ConnectionString.GetDatabaseType() == DatabaseType.Sqlite)
        {
            var path = new SqliteConnectionStringBuilder(clusterTarget.ConnectionString).DataSource;
            var directory = Path.GetDirectoryName(Path.GetFullPath(path));
            var prefix = Path.GetFileNameWithoutExtension(path) + "+es+";
            var extension = Path.GetExtension(path);
            foreach (var file in Directory.Exists(directory) ? Directory.EnumerateFiles(directory, prefix + "*" + extension) : [])
            {
                var name = Path.GetFileName(file)[prefix.Length..^extension.Length];
                if (!name.Contains('+'))
                {
                    result[new(name)] = new(new SqliteConnectionStringBuilder(clusterTarget.ConnectionString) { DataSource = file, Mode = SqliteOpenMode.ReadOnly }.ConnectionString, clusterTarget.Schema, null);
                }
            }
        }
        return result;
    }

    async Task<SqlTarget> GenerationTarget(DatabaseIdentity identity, string physicalName)
    {
        var resolved = await _resolution.Resolve(identity, ConnectionPurpose.Runtime);
        var connectionString = SqlConnectionStrings.OwnsPlacement(resolved)
            ? options.Value.Storage.ConnectionDetails
            : new SqlDatabaseCatalog(options.Value.Storage.ConnectionDetails).ConnectionString(physicalName);
        return TargetFor(identity, ConnectionPurpose.Runtime, connectionString, resolved);
    }
}
