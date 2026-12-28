// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps;

/// <summary>
/// Represents what is shared while pending futures are resolved for one event.
/// </summary>
/// <param name="View">The view of the pending futures.</param>
/// <param name="Hydrator">Reads the events of futures that wait as references.</param>
/// <param name="Copies">Compares futures that wait as copies with the event sequence.</param>
/// <param name="Queued">The futures already resolved or removed.</param>
internal sealed record FuturesPass(
    ProjectionFuturesView View,
    ProjectionFutureHydrator Hydrator,
    ProjectionFutureCopies Copies,
    HashSet<ProjectionFutureId> Queued)
{
    /// <summary>Gets the futures that were found not to be resolvable now, and why. A future that waits for another reason is not among them.</summary>
    internal Dictionary<ProjectionFutureId, ParkReason> NotResolved { get; } = [];

    /// <summary>Gets the futures that can still be resolved by a projection reading a given event sequence.</summary>
    /// <param name="projection">The projection.</param>
    /// <returns>The waiting futures.</returns>
    internal IEnumerable<ProjectionFuture> Waiting(IProjection projection) =>
        View.Futures.Where(future => !Queued.Contains(future.Id) && !View.IsFromAnotherSequence(future, projection.EventSequenceId));
}
