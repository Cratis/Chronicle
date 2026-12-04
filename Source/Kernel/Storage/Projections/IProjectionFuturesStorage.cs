// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Storage.Projections;

/// <summary>
/// Defines a storage for projection futures.
/// </summary>
public interface IProjectionFuturesStorage
{
    /// <summary>
    /// Save a future for a projection.
    /// </summary>
    /// <param name="projectionId">The projection identifier.</param>
    /// <param name="future">The future to save.</param>
    /// <returns>Awaitable task.</returns>
    Task Save(ProjectionId projectionId, ProjectionFuture future);

    /// <summary>
    /// Get all futures for a projection.
    /// </summary>
    /// <param name="projectionId">The projection identifier.</param>
    /// <returns>Collection of futures.</returns>
    Task<IEnumerable<ProjectionFuture>> GetForProjection(ProjectionId projectionId);

    /// <summary>
    /// Get candidates for the awaited parent, including futures at that path without a canonical key.
    /// </summary>
    /// <param name="projectionId">The projection identifier.</param>
    /// <param name="parentPath">The stored parent path.</param>
    /// <param name="canonicalKey">The canonical key of the awaited parent.</param>
    /// <returns>Candidate futures; the caller verifies each candidate's parent key.</returns>
    // A future's parent key is fixed at creation. Old writers cannot change it, so including null keys
    // finds unindexed futures, and verifying the parent key rejects false positives.
    Task<IEnumerable<ProjectionFuture>> GetAwaiting(ProjectionId projectionId, PropertyPath parentPath, string canonicalKey);

    /// <summary>
    /// Remove a future.
    /// </summary>
    /// <param name="projectionId">The projection identifier.</param>
    /// <param name="futureId">The future identifier to remove.</param>
    /// <returns>Awaitable task.</returns>
    Task Remove(ProjectionId projectionId, ProjectionFutureId futureId);

    /// <summary>
    /// Remove all futures for a projection.
    /// </summary>
    /// <param name="projectionId">The projection identifier.</param>
    /// <returns>Awaitable task.</returns>
    Task RemoveAllForProjection(ProjectionId projectionId);
}
