// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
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
    public async Task<EventSequenceNumber?> GetSplicePoint(BranchSuffix suffix, ReadModelContainerName container, string key)
    {
        var hash = Hash(key);
        await using var scope = await database.Namespace(eventStore, @namespace);
        var value = await ForContainer(scope.DbContext, suffix, SplicePoints(container))
            .WhereExact(scope.DbContext, entry => entry.KeyHash, hash)
            .Select(entry => entry.Key)
            .FirstOrDefaultAsync();
        return value is not null && ulong.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var splicePoint) ? new EventSequenceNumber(splicePoint) : null;
    }

    /// <inheritdoc/>
    public async Task SetSplicePoint(BranchSuffix suffix, ReadModelContainerName container, string key, EventSequenceNumber splicePoint)
    {
        var entry = new BranchTombstoneEntry
        {
            Suffix = suffix.Value,
            Container = SplicePoints(container).Value,
            KeyHash = Hash(key),
            Key = splicePoint.Value.ToString(CultureInfo.InvariantCulture)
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
    public async Task Clear(BranchSuffix suffix, ReadModelContainerName container)
    {
        await using var scope = await database.Namespace(eventStore, @namespace);
        await ForContainer(scope.DbContext, suffix, container).ExecuteDeleteAsync();
        await ForContainer(scope.DbContext, suffix, SplicePoints(container)).ExecuteDeleteAsync();
    }

    /// <summary>
    /// Splice points are kept in the same table, under the container's name with a suffix no container name has. The row
    /// is found by the hash of the instance's key, like a tombstone, and holds the splice point where a tombstone holds the key.
    /// </summary>
    /// <param name="container">The <see cref="ReadModelContainerName"/>.</param>
    /// <returns>The name the splice points of the container are kept under.</returns>
    static ReadModelContainerName SplicePoints(ReadModelContainerName container) => new($"{container.Value}#splice");

    static IQueryable<BranchTombstoneEntry> ForContainer(NamespaceDbContext context, BranchSuffix suffix, ReadModelContainerName container) =>
        context.BranchTombstones
            .AsNoTracking()
            .WhereExact(context, tombstone => tombstone.Suffix, suffix.Value)
            .WhereExact(context, tombstone => tombstone.Container, container.Value);

    static string Hash(string key) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
}
