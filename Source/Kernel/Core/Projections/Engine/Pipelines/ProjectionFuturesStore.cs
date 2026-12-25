// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.Engine.Pipelines;

/// <summary>
/// Forwards pipeline futures operations to their existing projection futures grain.
/// </summary>
/// <param name="futures">The projection futures grain.</param>
internal sealed class ProjectionFuturesStore(IProjectionFutures futures) : IProjectionFuturesStore
{
    /// <inheritdoc/>
    public Task<IEnumerable<ProjectionFuture>> GetFutures() => futures.GetFuturesWithReferences();

    /// <inheritdoc/>
    public Task<ProjectionFuturesSnapshot> GetFuturesIfChanged(ProjectionFuturesStamp? known) => futures.GetFuturesWithReferencesIfChanged(known);

    /// <inheritdoc/>
    public Task<int> AddFuture(ProjectionFuture future) =>
        future.IsReference ? futures.AddFutureReference(future, pinned: false) : futures.AddFuture(future);

    /// <inheritdoc/>
    public Task<int> AddPinnedFuture(ProjectionFuture future) =>
        future.IsReference ? futures.AddFutureReference(future, pinned: true) : futures.AddPinnedFuture(future);

    /// <inheritdoc/>
    public Task ResolveFuture(ProjectionFutureId futureId) => futures.ResolveFuture(futureId);

    /// <inheritdoc/>
    public Task<int> EnforcePendingCap(EventSequenceId current) => futures.EnforcePendingCap(current);

    /// <inheritdoc/>
    public Task<bool> ReportRetryFailed(ProjectionFutureId futureId, EventSequenceId current) => futures.ReportRetryFailed(futureId, current);

    /// <inheritdoc/>
    public Task<bool> ReportNotApplicable(ProjectionFutureId futureId, ParkReason reason, EventSequenceId current) =>
        futures.ReportNotApplicable(futureId, reason, current);

    /// <inheritdoc/>
    public Task<int> GetParkedCount() => futures.GetParkedCount();
}
