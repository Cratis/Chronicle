// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;
using Cratis.Chronicle.Storage.Sql.EventStores.Occurrences;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces;

/// <summary>
/// Represents an implementation of <see cref="INamespaceStorage"/> for SQL.
/// </summary>
/// <param name="eventStore">The event store.</param>
/// <param name="database">The <see cref="IDatabase"/> to use for storage operations.</param>
/// <param name="lifecycles">The optional namespace lifecycles; namespaces they no longer admit are left out of the listing.</param>
public class NamespaceStorage(EventStoreName eventStore, IDatabase database, INamespaceLifecycleStorage? lifecycles = null) : INamespaceStorage
{
    readonly SqlStorageTelemetry _telemetry = SqlStorageTelemetry.For(database);

    /// <inheritdoc/>
    public async Task Create(EventStoreNamespaceName name, DateTimeOffset created)
    {
        if (database is Database sql)
        {
            await sql.BindNamespace(eventStore, name);
        }

        await using var scope = await database.EventStore(eventStore);
        if (await scope.DbContext.Namespaces.FindAsync(name.ToString()) is not null)
        {
            return;
        }

        await scope.DbContext.Namespaces.AddAsync(new Namespace { Name = name.ToString(), Created = created });
        try
        {
            await scope.DbContext.SaveChangesAsync();
        }
        catch (DbUpdateException error) when (StorageWriteConflicts.IsUnique(error))
        {
            scope.DbContext.ChangeTracker.Clear();
            if (!await scope.DbContext.Namespaces.AnyAsync(existing => existing.Name == name.Value))
            {
                throw;
            }

            _telemetry.RecoveredCollision("namespace");
        }
    }

    /// <inheritdoc/>
    public async Task Delete(EventStoreNamespaceName name)
    {
        await using var scope = await database.EventStore(eventStore);
        scope.DbContext.Namespaces.Remove(new Namespace { Name = name.ToString() });
        await scope.DbContext.SaveChangesAsync();
    }

    /// <inheritdoc/>
    public async Task Ensure(EventStoreNamespaceName name)
    {
        if (database is Database sql)
        {
            await sql.BindNamespace(eventStore, name);
        }

        await using var scope = await database.EventStore(eventStore);
        var result = await scope.DbContext.Namespaces.FindAsync(name.ToString());
        if (result is null)
        {
            await Create(name, DateTimeOffset.UtcNow);
        }
    }

    /// <inheritdoc/>
    public async Task<bool> IsListed(EventStoreNamespaceName name)
    {
        await using var scope = await database.EventStore(eventStore);
        var candidates = await scope.DbContext.Namespaces.Where(row => row.Name == name.Value).Select(row => row.Name).ToListAsync();

        // Database equality can be case-insensitive or ignore trailing spaces. Require the stored spelling.
        return candidates.Contains(name.Value, StringComparer.Ordinal);
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<NamespaceState>> GetAll()
    {
        await using var scope = await database.EventStore(eventStore);
        var rows = await scope.DbContext.Namespaces.Select(ns => new { ns.Name, ns.Created }).ToListAsync();
        var listed = rows.Select(r => new NamespaceState(r.Name, r.Created)).ToArray();
        return lifecycles is null ? listed : await NamespaceAdmission.Admitted(listed, lifecycles);
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<NamespaceState>> GetAllWithoutProvisioning()
    {
        await using var scope = await database.ExistingEventStore(eventStore)
            ?? throw new InvalidOperationException("The existing event store inventory could not be verified without provisioning storage.");

        var rows = await scope.DbContext.Namespaces.Select(ns => new { ns.Name, ns.Created }).ToListAsync();
        return rows.Select(row => new NamespaceState(row.Name, row.Created)).ToArray();
    }

    /// <inheritdoc/>
    public ISubject<IEnumerable<NamespaceState>> ObserveAll() => LiveQuery.Observe(GetAll, database, "namespaces", watch: WatchedTables.Of(() => database.EventStore(eventStore), context => context.Namespaces));
}
