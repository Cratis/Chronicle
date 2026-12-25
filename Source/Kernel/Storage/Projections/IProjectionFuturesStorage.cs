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
    /// Save a future for a projection. A parked future stays parked and keeps its reason and parked time.
    /// </summary>
    /// <remarks>
    /// A future stripped by <see cref="StripAndPark"/> is left untouched, because saving it would bring back what was removed.
    /// </remarks>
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
    /// Park a pending future, so that it is no longer returned as pending. Everything it holds stays stored.
    /// A future that does not exist or is already parked is left untouched, including its reason and parked time.
    /// </summary>
    /// <param name="projectionId">The projection identifier.</param>
    /// <param name="futureId">The future identifier to park.</param>
    /// <param name="reason">The reason it is parked.</param>
    /// <param name="at">When it was parked.</param>
    /// <returns>The number of futures parked, 0 or 1.</returns>
    Task<int> Park(ProjectionId projectionId, ProjectionFutureId futureId, ParkReason reason, DateTimeOffset at);

    /// <summary>
    /// Re-admit parked futures as pending. Clears the reason and parked time and restarts the age clock by setting
    /// the created time to <paramref name="at"/>. Futures that do not exist or are not parked are left untouched, and so are
    /// futures stripped by <see cref="StripAndPark"/>, because there is nothing left in them to apply.
    /// </summary>
    /// <param name="projectionId">The projection identifier.</param>
    /// <param name="futureIds">The future identifiers to re-admit.</param>
    /// <param name="at">When they were re-admitted.</param>
    /// <returns>The number of futures re-admitted.</returns>
    Task<int> Readmit(ProjectionId projectionId, IEnumerable<ProjectionFutureId> futureIds, DateTimeOffset at);

    /// <summary>
    /// Replace the content of a stored future with a reference to its event, in one atomic write. The payload, the event context,
    /// the parent key and the canonical parent key are removed, and this cannot be undone. A pending future stays pending, a parked
    /// one stays parked with its reason and parked time, and the created time is kept.
    /// </summary>
    /// <param name="projectionId">The projection identifier.</param>
    /// <param name="reference">The reference to store. Its identifier selects the future to replace.</param>
    /// <returns>1 when the future was replaced; 0 when it does not exist, is already a reference or was stripped by <see cref="StripAndPark"/>.</returns>
    /// <exception cref="ProjectionFutureReferenceHasNoEventSequence">The exception that is thrown, before anything is written, when the reference does not name its event sequence.</exception>
    Task<int> ConvertToReference(ProjectionId projectionId, ProjectionFuture reference);

    /// <summary>
    /// Remove everything that can identify a person from a pending or parked future and leave it parked, in one atomic write.
    /// The payload, the event context, the event source identifier, the parent key, the canonical parent key and any value derived
    /// from them are removed, and this cannot be undone. The identifier, projection identifier, sequence number, event type and
    /// created time are kept.
    /// </summary>
    /// <param name="projectionId">The projection identifier.</param>
    /// <param name="futureId">The future identifier to strip.</param>
    /// <param name="reason">The reason it is parked. Replaces the reason of a future that is already parked.</param>
    /// <param name="at">When it was parked. A future that is already parked keeps its parked time.</param>
    /// <returns>1 when the future was stripped; 0 when it does not exist, is a reference or is already stripped.</returns>
    Task<int> StripAndPark(ProjectionId projectionId, ProjectionFutureId futureId, ParkReason reason, DateTimeOffset at);

    /// <summary>
    /// Get whose data a stored future holds, without reading its payload.
    /// </summary>
    /// <param name="projectionId">The projection identifier.</param>
    /// <param name="futureId">The future identifier.</param>
    /// <returns>The <see cref="StoredFutureSubject"/>, or null when the future does not exist.</returns>
    Task<StoredFutureSubject?> GetStoredSubject(ProjectionId projectionId, ProjectionFutureId futureId);

    /// <summary>
    /// Get a page of the parked futures for a projection, in a stable order so that consecutive pages do not overlap.
    /// </summary>
    /// <param name="projectionId">The projection identifier.</param>
    /// <param name="skip">Number of parked futures to skip.</param>
    /// <param name="take">Maximum number of parked futures to return.</param>
    /// <returns>Collection of parked futures.</returns>
    Task<IEnumerable<ParkedProjectionFuture>> GetParked(ProjectionId projectionId, int skip, int take);

    /// <summary>
    /// Get the parked futures for a projection that come after a given one, in the order of their identifiers in storage. A future that
    /// stays parked is never passed over when others are parked or leave between two pages.
    /// </summary>
    /// <param name="projectionId">The projection identifier.</param>
    /// <param name="after">The last future of the previous page, or null for the first page. It does not have to exist anymore.</param>
    /// <param name="take">Maximum number of parked futures to return.</param>
    /// <returns>Collection of parked futures.</returns>
    Task<IEnumerable<ParkedProjectionFuture>> GetParkedAfter(ProjectionId projectionId, ProjectionFutureId? after, int take);

    /// <summary>
    /// Get the parked futures with the given identifiers. Identifiers that do not exist or are not parked are left out.
    /// </summary>
    /// <param name="projectionId">The projection identifier.</param>
    /// <param name="futureIds">The future identifiers to get.</param>
    /// <returns>Collection of parked futures.</returns>
    Task<IEnumerable<ParkedProjectionFuture>> GetParkedByIds(ProjectionId projectionId, IEnumerable<ProjectionFutureId> futureIds);

    /// <summary>
    /// Get when the future that has been parked the longest was parked.
    /// </summary>
    /// <param name="projectionId">The projection identifier.</param>
    /// <returns>The oldest parked time, or null when no future is parked.</returns>
    Task<DateTimeOffset?> GetOldestParkedAt(ProjectionId projectionId);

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
