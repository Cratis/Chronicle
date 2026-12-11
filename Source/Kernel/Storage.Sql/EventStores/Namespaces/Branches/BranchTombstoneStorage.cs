// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.Branches;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Branches;

/// <summary>
/// Represents an implementation of <see cref="IBranchTombstoneStorage"/> for SQL.
/// </summary>
/// <param name="eventStore">The <see cref="EventStoreName"/>.</param>
/// <param name="namespace">The <see cref="EventStoreNamespaceName"/>.</param>
/// <param name="database">The <see cref="IDatabase"/>.</param>
public class BranchTombstoneStorage(EventStoreName eventStore, EventStoreNamespaceName @namespace, IDatabase database) : IBranchTombstoneStorage
{
    /// <inheritdoc/>
    public async Task<bool> Contains(BranchSuffix suffix, ReadModelContainerName container, string key)
    {
        var hash = Hash(key);
        await using var scope = await database.Namespace(eventStore, @namespace);
        return await ForContainer(scope.DbContext, suffix, container)
            .WhereExact(scope.DbContext, tombstone => tombstone.KeyHash, hash)
            .AnyAsync();
    }

    /// <inheritdoc/>
    public async Task<IReadOnlySet<string>> GetAll(BranchSuffix suffix, ReadModelContainerName container)
    {
        await using var scope = await database.Namespace(eventStore, @namespace);
        var keys = await ForContainer(scope.DbContext, suffix, container).Select(tombstone => tombstone.Key).ToListAsync();
        return keys.ToHashSet(StringComparer.Ordinal);
    }

    /// <inheritdoc/>
    public async Task Add(BranchSuffix suffix, ReadModelContainerName container, string key)
    {
        var entry = new BranchTombstoneEntry
        {
            Suffix = suffix.Value,
            Container = container.Value,
            KeyHash = Hash(key),
            Key = key
        };

        await using var scope = await database.Namespace(eventStore, @namespace);
        await scope.DbContext.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            scope.DbContext.ChangeTracker.Clear();
            await scope.DbContext.BranchTombstones.Upsert(entry);
            await scope.DbContext.SaveChangesAsync();
        });
    }

    /// <inheritdoc/>
    public async Task Remove(BranchSuffix suffix, ReadModelContainerName container, string key)
    {
        var hash = Hash(key);
        await using var scope = await database.Namespace(eventStore, @namespace);
        await ForContainer(scope.DbContext, suffix, container)
            .WhereExact(scope.DbContext, tombstone => tombstone.KeyHash, hash)
            .ExecuteDeleteAsync();
    }

    /// <inheritdoc/>
    public async Task Clear(BranchSuffix suffix, ReadModelContainerName container)
    {
        await using var scope = await database.Namespace(eventStore, @namespace);
        await ForContainer(scope.DbContext, suffix, container).ExecuteDeleteAsync();
    }

    static IQueryable<BranchTombstoneEntry> ForContainer(NamespaceDbContext context, BranchSuffix suffix, ReadModelContainerName container) =>
        context.BranchTombstones
            .AsNoTracking()
            .WhereExact(context, tombstone => tombstone.Suffix, suffix.Value)
            .WhereExact(context, tombstone => tombstone.Container, container.Value);

    static string Hash(string key) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
}
