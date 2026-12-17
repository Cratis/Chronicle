// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using Cratis.Choreography.Storage.Sql.Jobs;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.Sql.Cluster;
using Cratis.Chronicle.Storage.Sql.EventStores;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Storage.Sql.Schema;

/// <summary>
/// Visits every known SQL scope using the schema connection identity.
/// </summary>
/// <param name="database">The SQL database.</param>
/// <param name="logger">The schema logger.</param>
public class SchemaProvisioner(Database database, ILogger<SchemaProvisioner> logger) : ISchemaProvisioner
{
    static readonly string[] _sequences = [WellKnownEventSequences.EventLog, WellKnownEventSequences.System, WellKnownEventSequences.Outbox];

    /// <inheritdoc/>
    public Task<SchemaReport> Migrate(SchemaScope scope) => Migrate(scope, CancellationToken.None);

    /// <inheritdoc/>
    public Task<SchemaReport> Migrate(SchemaScope scope, CancellationToken cancellationToken) => Run(scope, false, cancellationToken);

    /// <inheritdoc/>
    public Task<SchemaReport> Verify(SchemaScope scope) => Verify(scope, CancellationToken.None);

    /// <inheritdoc/>
    public Task<SchemaReport> Verify(SchemaScope scope, CancellationToken cancellationToken) => Run(scope, true, cancellationToken);

    async Task<SchemaReport> Run(SchemaScope scope, bool verify, CancellationToken cancellationToken)
    {
        var traversal = new Traversal(verify, cancellationToken);
        await Visit<ClusterDbContext>(DatabaseIdentity.Cluster, static opts => new ClusterDbContext(opts), traversal, async cluster =>
        {
            var stores = (await cluster.EventStores.Select(store => store.Name).ToListAsync(traversal.VerifyCancellation))
                .Concat(scope.EventStores).Append(EventStoreName.System.Value).Distinct(StringComparer.Ordinal);
            foreach (var store in stores)
            {
                await VisitStore(store, scope, traversal);
                if (!traversal.Verify && !await cluster.EventStores.AnyAsync(row => row.Name == store))
                {
                    cluster.EventStores.Add(new EventStore { Name = store });
                    await cluster.SaveChangesAsync();
                }
            }
        });
        return new(traversal.Results);
    }

    Task VisitStore(string store, SchemaScope scope, Traversal traversal) =>
        Visit<EventStoreDbContext>(DatabaseIdentity.Store(store), static opts => new EventStoreDbContext(opts), traversal, async context =>
        {
            var namespaces = (await context.Namespaces.Select(ns => ns.Name).ToListAsync(traversal.VerifyCancellation))
                .Concat(scope.EventStores.Contains(store, StringComparer.Ordinal) ? scope.Namespaces : []).Append(EventStoreNamespaceName.Default.Value).Distinct(StringComparer.Ordinal);

            // A rehearsal's own database and a branch's suffixed tables are prepared when it is registered or started.
            foreach (var ns in namespaces.Where(ns => !Concepts.Branches.BranchScope.IsScoped(ns)))
            {
                traversal.VerifyCancellation.ThrowIfCancellationRequested();
                var identity = await database.CurrentNamespaceIdentity(store, ns);
                await Visit<NamespaceDbContext>(identity, static opts => new NamespaceDbContext(opts), traversal, ctx => PrepareNamespace(identity, ctx, traversal));
                await Visit<JobsDbContext>(identity, static opts => new JobsDbContext(opts), traversal, _ => Task.CompletedTask);
                if (!traversal.Verify && !await context.Namespaces.AnyAsync(row => row.Name == ns))
                {
                    context.Namespaces.Add(new Namespace { Name = ns, Created = DateTimeOffset.UtcNow });
                    await context.SaveChangesAsync();
                }
            }
        });

    async Task PrepareNamespace(DatabaseIdentity identity, NamespaceDbContext context, Traversal traversal)
    {
        var tables = await SchemaTables.Read(context, traversal.VerifyCancellation);
        if (traversal.Verify)
        {
            var missing = _sequences.Append(EventSequenceMigrator.NamedTagsTable).Where(name => !tables.ContainsKey(name)).ToArray();
            traversal.Results.Add(new($"{identity}:sequences", context.Database.GetDbConnection().Database, missing, []));
            if (missing.Length != 0)
            {
                SchemaProvisionerLogging.ScopePending(logger, identity.ToString(), context.Database.GetDbConnection().Database, string.Join(", ", missing));
            }
        }
        else
        {
            var sequences = _sequences.Concat(tables.Where(table => SchemaTables.IsSequence(table.Value)).Select(table => table.Key)).Distinct(StringComparer.Ordinal);
            var pending = await database.PrepareSequences(identity, sequences, traversal.CancellationToken);
            traversal.Results.Add(new($"{identity}:sequences", context.Database.GetDbConnection().Database, pending, []));
        }

        try
        {
            traversal.VerifyCancellation.ThrowIfCancellationRequested();
            var name = await database.PrepareReadModels(identity, traversal.Verify);
            traversal.Results.Add(new($"{identity}:read-models", name, [], []));
        }
        catch (SchemaNotCurrent error) when (traversal.Verify)
        {
            traversal.Results.Add(new($"{identity}:read-models", error.Database, error.Pending, []));
        }
    }

    async Task Visit<TContext>(DatabaseIdentity identity, Func<DbContextOptions<TContext>, TContext> create, Traversal traversal, Func<TContext, Task> visit)
        where TContext : DbContext
    {
        var scope = $"{identity}:{typeof(TContext).Name}";
        var timer = Stopwatch.StartNew();
        traversal.VerifyCancellation.ThrowIfCancellationRequested();
        try
        {
            await using var context = await database.SchemaContext(identity, create, traversal.Verify, traversal.VerifyCancellation);
            var applied = (await context.Database.GetAppliedMigrationsAsync(traversal.VerifyCancellation)).ToArray();
            var unknown = applied.Except(context.Database.GetMigrations(), StringComparer.Ordinal).ToArray();
            var name = context.Database.GetDbConnection().Database;
            traversal.Results.Add(new(scope, name, [], unknown));
            SchemaProvisionerLogging.ScopeCurrent(logger, scope, name, timer.Elapsed);
            if (unknown.Length != 0)
            {
                SchemaProvisionerLogging.NewerMigrationsPresent(logger, name, string.Join(", ", unknown));
            }

            await visit(context);
        }
        catch (SchemaNotCurrent error) when (traversal.Verify)
        {
            traversal.Results.Add(new(scope, error.Database, error.Pending, []));
            SchemaProvisionerLogging.ScopePending(logger, scope, error.Database, string.Join(", ", error.Pending));
        }
    }

    sealed record Traversal(bool Verify, CancellationToken CancellationToken)
    {
        /// <summary>
        /// Gets the cancellation that stops the traversal and its reads. Verify is read-only, so it stops anywhere; migrate keeps
        /// stopping only optional index builds, so a cancelled migration never leaves a scope half registered.
        /// </summary>
        public CancellationToken VerifyCancellation => Verify ? CancellationToken : CancellationToken.None;

        public List<SchemaScopeResult> Results { get; } = [];
    }
}
