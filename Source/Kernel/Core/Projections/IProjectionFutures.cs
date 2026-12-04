// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Properties;
using Orleans.CodeGeneration;

namespace Cratis.Chronicle.Projections;

/// <summary>
/// Defines projection futures management.
/// </summary>
[Version(2)]
public interface IProjectionFutures : IGrainWithStringKey
{
    /// <summary>
    /// Get all pending futures that need resolution.
    /// </summary>
    /// <returns>Collection of <see cref="ProjectionFuture"/> instances.</returns>
    Task<IEnumerable<ProjectionFuture>> GetFutures();

    /// <summary>
    /// Get pending futures whose parent path and key match the awaited parent.
    /// </summary>
    /// <param name="parentPath">The stored parent path.</param>
    /// <param name="parentKey">The key used to verify each candidate.</param>
    /// <param name="canonicalParentKey">The key canonicalized against the read model schema, or <see langword="null"/> to search without an index.</param>
    /// <returns>The matching futures, including any persisted by other activations.</returns>
    Task<IEnumerable<ProjectionFuture>> GetFuturesAwaiting(PropertyPath parentPath, Key parentKey, string? canonicalParentKey);

    /// <summary>
    /// Get the pending futures only when they changed since the caller last saw them.
    /// </summary>
    /// <param name="known">The <see cref="ProjectionFuturesStamp"/> the caller last received, if any.</param>
    /// <returns>A <see cref="ProjectionFuturesSnapshot"/> carrying the futures only when <paramref name="known"/> is not the current stamp.</returns>
    Task<ProjectionFuturesSnapshot> GetFuturesIfChanged(ProjectionFuturesStamp? known);

    /// <summary>
    /// Add a future that needs resolution.
    /// </summary>
    /// <param name="future">The <see cref="ProjectionFuture"/> to add.</param>
    /// <returns>The number of futures pending resolution after the add.</returns>
    Task<int> AddFuture(ProjectionFuture future);

    /// <summary>
    /// Adds a pinned clause's future, retaining different generations of one physical event.
    /// </summary>
    /// <param name="future">The released future to add.</param>
    /// <returns>The number of pending futures.</returns>
    Task<int> AddPinnedFuture(ProjectionFuture future) => Task.FromException<int>(new EventGenerationDeliveryNotSupported());

    /// <summary>
    /// Resolve a future that has been successfully resolved.
    /// </summary>
    /// <param name="futureId">The identifier of the future to resolve.</param>
    /// <returns>Awaitable task.</returns>
    Task ResolveFuture(ProjectionFutureId futureId);
}
