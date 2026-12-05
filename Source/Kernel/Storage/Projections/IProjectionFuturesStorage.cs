// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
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
    /// Get the pending futures for a projection. Parked futures are not included; a future stored without a state is pending.
    /// </summary>
    /// <param name="projectionId">The projection identifier.</param>
    /// <returns>Collection of pending futures.</returns>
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

    /// <summary>
    /// Park a future. The future stays stored with its full payload but is no longer returned as pending.
    /// Does nothing for a future that does not exist, and is idempotent for one that is already parked.
    /// </summary>
    /// <param name="projectionId">The projection identifier.</param>
    /// <param name="futureId">The future identifier to park.</param>
    /// <param name="reason">The reason it is parked.</param>
    /// <param name="at">When it was parked.</param>
    /// <returns>Awaitable task.</returns>
    Task Park(ProjectionId projectionId, ProjectionFutureId futureId, ParkReason reason, DateTimeOffset at);

    /// <summary>
    /// Re-admit parked futures as pending. Clears the reason and parked time and restarts the age clock by setting
    /// the created time to <paramref name="at"/>. Futures that do not exist or are not parked are left untouched.
    /// </summary>
    /// <param name="projectionId">The projection identifier.</param>
    /// <param name="futureIds">The future identifiers to re-admit.</param>
    /// <param name="at">When they were re-admitted.</param>
    /// <returns>Awaitable task.</returns>
    Task Readmit(ProjectionId projectionId, IEnumerable<ProjectionFutureId> futureIds, DateTimeOffset at);

    /// <summary>
    /// Get a page of the parked futures for a projection, in a stable order so that consecutive pages do not overlap.
    /// </summary>
    /// <param name="projectionId">The projection identifier.</param>
    /// <param name="skip">Number of parked futures to skip.</param>
    /// <param name="take">Maximum number of parked futures to return.</param>
    /// <returns>Collection of parked futures.</returns>
    Task<IEnumerable<ParkedProjectionFuture>> GetParked(ProjectionId projectionId, int skip, int take);

    /// <summary>
    /// Count the parked futures for a projection.
    /// </summary>
    /// <param name="projectionId">The projection identifier.</param>
    /// <returns>The number of parked futures.</returns>
    Task<int> CountParked(ProjectionId projectionId);

    /// <summary>
    /// Get the parked futures created from a given event, for de-duplication.
    /// </summary>
    /// <param name="projectionId">The projection identifier.</param>
    /// <param name="sequenceNumber">The sequence number of the event.</param>
    /// <returns>Identifiers and event types of the parked futures.</returns>
    Task<IEnumerable<ParkedFutureReference>> GetParkedIdsForEvent(ProjectionId projectionId, EventSequenceNumber sequenceNumber);
}
