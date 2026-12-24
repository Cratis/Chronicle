// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Properties;
using Orleans.CodeGeneration;

namespace Cratis.Chronicle.Projections;

/// <summary>
/// Defines projection futures management.
/// </summary>
/// <remarks>
/// Methods that do not name references never return one and refuse to add one, because a silo from before version 3 would read a
/// reference as an event without content. Calls to the methods that do name them are routed to silos that can resolve references.
/// </remarks>
[Version(4)]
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
    /// Get all pending futures that need resolution, including those stored as event references.
    /// </summary>
    /// <returns>Collection of <see cref="ProjectionFuture"/> instances.</returns>
    Task<IEnumerable<ProjectionFuture>> GetFuturesWithReferences();

    /// <summary>
    /// Get the pending futures, including those stored as event references, only when they changed since the caller last saw them.
    /// </summary>
    /// <param name="known">The <see cref="ProjectionFuturesStamp"/> the caller last received from this method, if any.</param>
    /// <returns>A <see cref="ProjectionFuturesSnapshot"/> carrying the futures only when <paramref name="known"/> is not the current stamp.</returns>
    Task<ProjectionFuturesSnapshot> GetFuturesWithReferencesIfChanged(ProjectionFuturesStamp? known);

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
    /// Adds a future that is stored as a reference to its event.
    /// </summary>
    /// <param name="future">The <see cref="ProjectionFuture"/> to add.</param>
    /// <param name="pinned">Whether different generations of one physical event are retained.</param>
    /// <returns>The number of futures pending resolution after the add.</returns>
    /// <exception cref="ProjectionFutureReferencesNotSupportedByCluster">Thrown when a silo in the cluster cannot resolve references.</exception>
    Task<int> AddFutureReference(ProjectionFuture future, bool pinned);

    /// <summary>
    /// Resolve a future that has been successfully resolved.
    /// </summary>
    /// <param name="futureId">The identifier of the future to resolve.</param>
    /// <returns>Awaitable task.</returns>
    Task ResolveFuture(ProjectionFutureId futureId);

    /// <summary>
    /// Reports that a future was retried and still could not be resolved. It is parked when it is older than the configured park age.
    /// </summary>
    /// <param name="futureId">The identifier of the future.</param>
    /// <param name="current">The event sequence the projection reads now.</param>
    /// <returns>True when the future is no longer pending; otherwise false.</returns>
    Task<bool> ReportRetryFailed(ProjectionFutureId futureId, EventSequenceId current);

    /// <summary>
    /// Reports that a future can never be resolved by the current projection. It is parked at once, whatever its age.
    /// </summary>
    /// <param name="futureId">The identifier of the future.</param>
    /// <param name="reason">Why the future does not apply.</param>
    /// <param name="current">The event sequence the projection reads now.</param>
    /// <returns>True when the future is no longer pending; otherwise false.</returns>
    Task<bool> ReportNotApplicable(ProjectionFutureId futureId, ParkReason reason, EventSequenceId current);

    /// <summary>
    /// Parks the oldest futures above the configured pending cap, at most one batch per call.
    /// </summary>
    /// <param name="current">The event sequence the projection reads now.</param>
    /// <returns>The number of futures pending afterwards.</returns>
    /// <remarks>A future that cannot be parked stays pending and does not stop the others.</remarks>
    Task<int> EnforcePendingCap(EventSequenceId current);

    /// <summary>
    /// Get the number of parked futures.
    /// </summary>
    /// <returns>The number of parked futures.</returns>
    Task<int> GetParkedCount();

    /// <summary>
    /// Get a page of the parked futures, without their content.
    /// </summary>
    /// <param name="skip">The number of futures to skip.</param>
    /// <param name="take">The maximum number of futures to return.</param>
    /// <returns>Collection of <see cref="ParkedFutureListing"/> instances.</returns>
    Task<IEnumerable<ParkedFutureListing>> GetParked(int skip, int take);

    /// <summary>
    /// Moves the given parked futures back to pending, within the batch size and the room under the pending cap.
    /// </summary>
    /// <param name="futureIds">The identifiers of the futures. Those that are not parked are ignored.</param>
    /// <param name="current">The event sequence the projection reads now. A future from another sequence stays parked.</param>
    /// <returns>The <see cref="ReadmitResult"/>.</returns>
    Task<ReadmitResult> Readmit(IEnumerable<ProjectionFutureId> futureIds, EventSequenceId current);

    /// <summary>
    /// Moves the next parked futures back to pending, within the batch size and the room under the pending cap.
    /// </summary>
    /// <param name="max">The maximum number of futures to move.</param>
    /// <param name="source">What started the re-admission.</param>
    /// <param name="current">The event sequence the projection reads now. A future from another sequence stays parked.</param>
    /// <returns>The <see cref="ReadmitResult"/>.</returns>
    /// <remarks>
    /// The number of futures checked and events read per call is limited, so a call can return before it has checked every parked future. The next call
    /// continues with the rest.
    /// </remarks>
    Task<ReadmitResult> ReadmitNext(int max, ReadmitSource source, EventSequenceId current);
}
