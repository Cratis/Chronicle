// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.Branches;

namespace Cratis.Chronicle.Storage.InMemory.Branches;

/// <summary>
/// Represents an in-memory implementation of <see cref="IBranchTombstoneStorage"/>.
/// </summary>
public class BranchTombstoneStorage : IBranchTombstoneStorage
{
    readonly ConcurrentDictionary<(string Suffix, string Container), ConcurrentDictionary<string, byte>> _tombstones = new();
    readonly ConcurrentDictionary<(string Suffix, string Container), ConcurrentDictionary<string, EventSequenceNumber>> _splicePoints = new();

    /// <inheritdoc/>
    public Task<bool> Contains(BranchSuffix suffix, ReadModelContainerName container, string key) =>
        Task.FromResult(_tombstones.TryGetValue((suffix.Value, container.Value), out var keys) && keys.ContainsKey(key));

    /// <inheritdoc/>
    public Task<IReadOnlySet<string>> GetAll(BranchSuffix suffix, ReadModelContainerName container) =>
        Task.FromResult<IReadOnlySet<string>>(
            _tombstones.TryGetValue((suffix.Value, container.Value), out var keys)
                ? new HashSet<string>(keys.Keys, StringComparer.Ordinal)
                : new HashSet<string>(StringComparer.Ordinal));

    /// <inheritdoc/>
    public Task Add(BranchSuffix suffix, ReadModelContainerName container, string key)
    {
        _tombstones.GetOrAdd((suffix.Value, container.Value), _ => new(StringComparer.Ordinal))[key] = 0;
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task Remove(BranchSuffix suffix, ReadModelContainerName container, string key)
    {
        if (_tombstones.TryGetValue((suffix.Value, container.Value), out var keys))
        {
            keys.TryRemove(key, out _);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task<EventSequenceNumber?> GetSplicePoint(BranchSuffix suffix, ReadModelContainerName container, string key) =>
        Task.FromResult(_splicePoints.TryGetValue((suffix.Value, container.Value), out var points) && points.TryGetValue(key, out var point) ? point : null);

    /// <inheritdoc/>
    public Task SetSplicePoint(BranchSuffix suffix, ReadModelContainerName container, string key, EventSequenceNumber splicePoint)
    {
        _splicePoints.GetOrAdd((suffix.Value, container.Value), _ => new(StringComparer.Ordinal))[key] = splicePoint;
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task Clear(BranchSuffix suffix, ReadModelContainerName container)
    {
        _tombstones.TryRemove((suffix.Value, container.Value), out _);
        _splicePoints.TryRemove((suffix.Value, container.Value), out _);
        return Task.CompletedTask;
    }
}
