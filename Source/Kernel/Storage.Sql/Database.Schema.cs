// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Connections;
using Cratis.Arc.EntityFrameworkCore;
using Cratis.Choreography.Storage.Sql.Jobs;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.Sql.Cluster;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;
using Cratis.Chronicle.Storage.Sql.Schema;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Storage.Sql;

/// <content>
/// The schema-identity entry points used by the one-shot provisioner.
/// </content>
public partial class Database
{
    ILogger<EventSequenceMigrator> CorrelationIndexLogger => serviceProvider.GetService<ILogger<EventSequenceMigrator>>() ?? NullLogger<EventSequenceMigrator>.Instance;

    /// <summary>
    /// Opens and prepares a scope using its schema identity.
    /// </summary>
    /// <typeparam name="TContext">The database context type.</typeparam>
    /// <param name="identity">The scope identity.</param>
    /// <param name="create">The context factory.</param>
    /// <param name="verify">Whether only read-only checks are permitted.</param>
    /// <param name="cancellationToken">Cancellation of the schema command.</param>
    /// <returns>The prepared context.</returns>
    internal async Task<TContext> SchemaContext<TContext>(DatabaseIdentity identity, Func<DbContextOptions<TContext>, TContext> create, bool verify, CancellationToken cancellationToken = default)
        where TContext : DbContext
    {
        var target = await Target(identity, ConnectionPurpose.Schema, verify);
        var context = create(BuildOptions<TContext>(target, verify ? SchemaMode.Verify : null));
        try
        {
            if (verify)
            {
                await VerifyDatabase(context, target);
                var pending = (await context.Database.GetPendingMigrationsAsync(cancellationToken)).ToArray();
                if (pending.Length != 0)
                {
                    throw new SchemaNotCurrent(context.Database.GetDbConnection().Database, identity.ToString(), pending);
                }
            }
            else
            {
                if (!CanCreateSchema && target.ConnectionString.GetDatabaseType() == DatabaseType.Sqlite &&
                    !await context.Database.GetInfrastructure().GetRequiredService<IRelationalDatabaseCreator>().ExistsAsync())
                {
                    throw new DatabaseDoesNotExist(context.Database.GetDbConnection().Database);
                }

                await EnsureMigratedOnce($"schema:{typeof(TContext).Name}:{identity}:{target.ConnectionString}", target, context);
                if (identity == DatabaseIdentity.Cluster && UsesBindings)
                {
                    await _databaseNames.ReserveCluster((ClusterDbContext)(DbContext)context);
                }
            }

            return context;
        }
        catch
        {
            await context.DisposeAsync();
            throw;
        }
    }

    /// <summary>
    /// Prepares the jobs schema for a namespace.
    /// </summary>
    /// <param name="store">The event store.</param>
    /// <param name="namespace">The namespace.</param>
    /// <returns>The preparation task.</returns>
    internal async Task PrepareJobs(EventStoreName store, EventStoreNamespaceName @namespace)
    {
        await using var context = await SchemaContext<JobsDbContext>(await CurrentNamespaceIdentity(store, @namespace), static opts => new JobsDbContext(opts), VerifySchema);
    }

    /// <summary>
    /// Prewarms the jobs schema on the runtime target before activating the jobs manager.
    /// </summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="namespace">The namespace.</param>
    /// <returns>The preparation task.</returns>
    internal async Task PrepareJobsStorage(EventStoreName eventStore, EventStoreNamespaceName @namespace)
    {
        if (VerifySchema)
        {
            return;
        }

        var identity = await CurrentNamespaceIdentity(eventStore, @namespace);
        var target = await JobsTarget(identity, KnownJobsConnectionStringAsync);
        var suffix = BranchScope.EventStoreSuffixOf(@namespace);
        await using var context = new JobsDbContext(JobsOptions(identity, target, suffix));
        await MigrateWithLock(context, target, $"jobs:{target.Schema}:{suffix.Value}");
    }

    /// <summary>
    /// Prepares or verifies the read-model database and its sink cycle receipts without creating dynamic tables.
    /// </summary>
    /// <param name="identity">The namespace identity.</param>
    /// <param name="verify">Whether only read-only checks are permitted.</param>
    /// <returns>The database name.</returns>
    internal async Task<string> PrepareReadModels(DatabaseIdentity identity, bool verify)
    {
        var target = await Target(identity with { Kind = DatabaseKind.ReadModels, StorageName = null }, ConnectionPurpose.Schema, verify);
        await using var context = new DbContext(BuildOptions<DbContext>(target, verify ? SchemaMode.Verify : null));
        if (verify)
        {
            await VerifyDatabase(context, target);
            await SinkCycleReceiptSchema.Validate(context);
            await SinkAppliedPositionSchema.Validate(context);
        }
        else
        {
            if (target.ConnectionString.GetDatabaseType() == DatabaseType.Sqlite)
            {
                await CreateDatabaseIfMissing(context, target, DatabaseType.Sqlite);
            }
            else
            {
                await EnsureDatabaseExists(context, target);
            }

            await SinkCycleReceiptSchema.Provision(context, serviceProvider);
            await SinkAppliedPositionSchema.Provision(context, serviceProvider);
        }

        return context.Database.GetDbConnection().Database;
    }

    /// <summary>
    /// Prepares the known event-sequence tables.
    /// </summary>
    /// <param name="identity">The namespace identity.</param>
    /// <param name="names">The sequence names.</param>
    /// <param name="cancellationToken">Cancellation of the schema command.</param>
    /// <returns>The optional indexes still pending after preparation.</returns>
    internal async Task<IReadOnlyList<string>> PrepareSequences(DatabaseIdentity identity, IEnumerable<string> names, CancellationToken cancellationToken)
    {
        var target = await Target(identity, ConnectionPurpose.Schema);
        var pending = new List<string>();
        var tags = true;
        foreach (var name in names)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await using var context = new EventSequenceDbContext(BuildOptions<EventSequenceDbContext>(target), name, eventSequenceMigrator);
            await EnsureTableMigrated(context, target);
            if (!await EventSequenceMigrator.EnsureCorrelationIndex(context, offline: true, CorrelationIndexLogger, cancellationToken))
            {
                pending.Add(EventSequenceMigrator.CorrelationIndexName(name));
            }

            // The named-tags table is shared by every sequence; it needs one attempt per run.
            foreach (var index in await EventSequenceMigrator.DropRedundantPrefixIndexes(context, eventSource: true, tags, offline: true, CorrelationIndexLogger, cancellationToken))
            {
                var entry = $"{index} (obsolete)";
                if (!pending.Contains(entry))
                {
                    pending.Add(entry);
                }
            }

            tags = false;
        }
        return pending;
    }

    async Task VerifyDatabase(DbContext context, Connections.SqlTarget target, CancellationToken cancellationToken = default)
    {
        if (!await context.Database.GetInfrastructure().GetRequiredService<IRelationalDatabaseCreator>().ExistsAsync(cancellationToken))
        {
            throw new SchemaNotCurrent(context.Database.GetDbConnection().Database, context.GetType().Name, ["database missing"]);
        }

        try
        {
            await EnsureSchema(context, target, target.ConnectionString.GetDatabaseType(), true, cancellationToken: cancellationToken);
        }
        catch (SchemaDoesNotExist)
        {
            throw new SchemaNotCurrent(context.Database.GetDbConnection().Database, context.GetType().Name, ["schema missing"]);
        }
    }
}
