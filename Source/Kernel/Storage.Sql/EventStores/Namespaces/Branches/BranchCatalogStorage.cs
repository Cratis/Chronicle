// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Branches;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Branches;

/// <summary>
/// Represents an implementation of <see cref="IBranchCatalogStorage"/> for SQL.
/// </summary>
/// <param name="eventStore">The <see cref="EventStoreName"/>.</param>
/// <param name="namespace">The <see cref="EventStoreNamespaceName"/>.</param>
/// <param name="database">The <see cref="IDatabase"/>.</param>
public class BranchCatalogStorage(EventStoreName eventStore, EventStoreNamespaceName @namespace, IDatabase database) : IBranchCatalogStorage
{
    static readonly int[] _openStatuses = [(int)BranchStatus.Active, (int)BranchStatus.Expiring, (int)BranchStatus.Expired];

    /// <inheritdoc/>
    public async Task Save(BranchDescriptor branch)
    {
        var entry = ToEntry(branch);
        await using var scope = await database.Namespace(eventStore, @namespace);
        await scope.DbContext.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            scope.DbContext.ChangeTracker.Clear();
            await scope.DbContext.Branches.Upsert(entry);
            await scope.DbContext.SaveChangesAsync();
        });
    }

    /// <inheritdoc/>
    public async Task Delete(BranchName name, BranchId id)
    {
        var nameKey = NameKey(name);
        await using var scope = await database.Namespace(eventStore, @namespace);
        await scope.DbContext.Branches
            .WhereExact(scope.DbContext, branch => branch.NameKey, nameKey)
            .WhereExact(scope.DbContext, branch => branch.BranchId, id.Value)
            .ExecuteDeleteAsync();
    }

    /// <inheritdoc/>
    public async Task<BranchDescriptor?> Get(BranchName name, BranchId id)
    {
        var nameKey = NameKey(name);
        await using var scope = await database.Namespace(eventStore, @namespace);
        var entry = await scope.DbContext.Branches
            .AsNoTracking()
            .WhereExact(scope.DbContext, branch => branch.NameKey, nameKey)
            .WhereExact(scope.DbContext, branch => branch.BranchId, id.Value)
            .FirstOrDefaultAsync();
        return entry is null ? null : ToDescriptor(entry);
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<BranchDescriptor>> GetOpen(BranchName name)
    {
        var nameKey = NameKey(name);
        await using var scope = await database.Namespace(eventStore, @namespace);
        var entries = await scope.DbContext.Branches
            .AsNoTracking()
            .WhereExact(scope.DbContext, branch => branch.NameKey, nameKey)
            .Where(branch => _openStatuses.Contains(branch.Status))
            .ToListAsync();
        return [.. entries.Select(ToDescriptor)];
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<BranchDescriptor>> GetOpen()
    {
        await using var scope = await database.Namespace(eventStore, @namespace);
        var entries = await scope.DbContext.Branches
            .AsNoTracking()
            .Where(branch => _openStatuses.Contains(branch.Status))
            .ToListAsync();
        return [.. entries.Select(ToDescriptor)];
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<BranchDescriptor>> GetStorageRemovalPending()
    {
        await using var scope = await database.Namespace(eventStore, @namespace);
        var entries = await scope.DbContext.Branches
            .AsNoTracking()
            .Where(branch => branch.StorageRemovalPending)
            .ToListAsync();
        return [.. entries.Select(ToDescriptor)];
    }

    /// <inheritdoc/>
    public async Task ClearStorageRemovalPending(BranchName name, BranchId id, DateTimeOffset lastChanged)
    {
        var nameKey = NameKey(name);
        await using var scope = await database.Namespace(eventStore, @namespace);
        await scope.DbContext.Branches
            .WhereExact(scope.DbContext, branch => branch.NameKey, nameKey)
            .WhereExact(scope.DbContext, branch => branch.BranchId, id.Value)
            .Where(branch => branch.StorageRemovalPending)
            .Where(branch => branch.LastChanged == lastChanged)
            .ExecuteUpdateAsync(setters => setters.SetProperty(branch => branch.StorageRemovalPending, false));
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<BranchDescriptor>> GetAll()
    {
        await using var scope = await database.Namespace(eventStore, @namespace);
        var entries = await scope.DbContext.Branches.AsNoTracking().ToListAsync();
        return [.. entries.Select(ToDescriptor)];
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<BranchDescriptor>> GetAllWithoutProvisioning()
    {
        await using var scope = await database.ExistingNamespace(eventStore, @namespace);
        if (scope is null)
        {
            return [];
        }

        var entries = await scope.DbContext.Branches.AsNoTracking().ToListAsync();
        return [.. entries.Select(ToDescriptor)];
    }

    static string NameKey(BranchName name) => name.Value.ToUpperInvariant();

    static BranchCatalogEntry ToEntry(BranchDescriptor branch) => new()
    {
        NameKey = NameKey(branch.Name),
        BranchId = branch.Id.Value,
        Name = branch.Name.Value,
        Kind = (int)branch.Kind,
        Origin = branch.Origin.Value,
        ForkPoint = unchecked((long)branch.ForkPoint.Value),
        MainForkPoint = unchecked((long)branch.MainForkPoint.Value),
        TagsJson = JsonSerializer.Serialize(branch.Tags.ToArray()),
        LeaseDurationTicks = branch.Lease?.Duration.Ticks,
        LeaseGracePeriodTicks = branch.Lease?.GracePeriod.Ticks,
        Status = (int)branch.Status,
        Suffix = branch.Suffix.Value,
        Started = branch.Started,
        LeaseExpires = branch.LeaseExpires,
        LastChanged = branch.LastChanged,
        AllowMerge = branch.AllowMerge,
        StorageRemovalPending = branch.StorageRemovalPending
    };

    static BranchDescriptor ToDescriptor(BranchCatalogEntry entry) => new(
        entry.Name,
        entry.BranchId,
        (BranchKind)entry.Kind,
        entry.Origin,
        new EventSequenceNumber(unchecked((ulong)entry.ForkPoint)),
        JsonSerializer.Deserialize<string[]>(entry.TagsJson) ?? [],
        LeaseOf(entry),
        (BranchStatus)entry.Status,
        new BranchSuffix(entry.Suffix),
        entry.Started,
        entry.LeaseExpires,
        entry.LastChanged,
        entry.AllowMerge)
    {
        MainForkPoint = new EventSequenceNumber(unchecked((ulong)entry.MainForkPoint)),
        StorageRemovalPending = entry.StorageRemovalPending
    };

    static BranchLease? LeaseOf(BranchCatalogEntry entry) =>
        entry.LeaseDurationTicks is { } duration && entry.LeaseGracePeriodTicks is { } grace
            ? new BranchLease(TimeSpan.FromTicks(duration), TimeSpan.FromTicks(grace))
            : null;
}
