// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Storage.Branches;

namespace Cratis.Chronicle.Storage.InMemory.Branches;

/// <summary>
/// Represents an in-memory implementation of <see cref="IBranchCatalogStorage"/>.
/// </summary>
public class BranchCatalogStorage : IBranchCatalogStorage
{
    readonly ConcurrentDictionary<(string Name, string Id), BranchDescriptor> _branches = new();

    /// <inheritdoc/>
    public Task Save(BranchDescriptor branch)
    {
        _branches[KeyFor(branch.Name, branch.Id)] = branch;
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task Delete(BranchName name, BranchId id)
    {
        _branches.TryRemove(KeyFor(name, id), out _);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task<BranchDescriptor?> Get(BranchName name, BranchId id) =>
        Task.FromResult(_branches.TryGetValue(KeyFor(name, id), out var branch) ? branch : null);

    /// <inheritdoc/>
    public Task<IEnumerable<BranchDescriptor>> GetOpen(BranchName name) =>
        Task.FromResult<IEnumerable<BranchDescriptor>>([.. _branches.Values.Where(branch => branch.Status.IsOpen() && string.Equals(branch.Name.Value, name.Value, StringComparison.OrdinalIgnoreCase))]);

    /// <inheritdoc/>
    public Task<IEnumerable<BranchDescriptor>> GetOpen() =>
        Task.FromResult<IEnumerable<BranchDescriptor>>([.. _branches.Values.Where(branch => branch.Status.IsOpen())]);

    /// <inheritdoc/>
    public Task<IEnumerable<BranchDescriptor>> GetAll() => Task.FromResult<IEnumerable<BranchDescriptor>>([.. _branches.Values]);

    /// <inheritdoc/>
    public Task<IEnumerable<BranchDescriptor>> GetStorageRemovalPending() =>
        Task.FromResult<IEnumerable<BranchDescriptor>>([.. _branches.Values.Where(branch => branch.StorageRemovalPending)]);

    /// <inheritdoc/>
    public Task ClearStorageRemovalPending(BranchName name, BranchId id, DateTimeOffset lastChanged)
    {
        var key = KeyFor(name, id);
        while (_branches.TryGetValue(key, out var branch) && branch.StorageRemovalPending && branch.LastChanged == lastChanged)
        {
            if (_branches.TryUpdate(key, branch with { StorageRemovalPending = false }, branch))
            {
                break;
            }
        }
        return Task.CompletedTask;
    }

    static (string Name, string Id) KeyFor(BranchName name, BranchId id) => (name.Value.ToUpperInvariant(), id.Value);
}
