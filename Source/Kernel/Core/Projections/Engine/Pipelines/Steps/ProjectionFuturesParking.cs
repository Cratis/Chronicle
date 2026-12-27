// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps;

/// <summary>
/// Reports futures that could not be resolved to the futures store, which decides whether to park them, and notices futures that were parked or made pending again.
/// </summary>
/// <remarks>
/// The handlers of one pipeline share one instance and can use it at the same time. Two of them can then report the same future, which the store allows.
/// </remarks>
/// <param name="futures">The <see cref="IProjectionFuturesStore"/> to report to.</param>
/// <param name="tracker">The <see cref="ProjectionFuturesTracker"/> that gives the time.</param>
/// <param name="logger">The <see cref="ILogger"/> for logging.</param>
/// <param name="releases">The <see cref="IClusterReleases"/> that knows whether every silo can park, or null when nothing can be parked.</param>
/// <param name="options">The parking settings, or null when nothing can be parked.</param>
internal sealed class ProjectionFuturesParking(
    IProjectionFuturesStore futures,
    ProjectionFuturesTracker tracker,
    ILogger<ResolveFutures> logger,
    IClusterReleases? releases,
    Configuration.ProjectionFutures? options)
{
    /// <summary>When each future was last reported without being parked.</summary>
    readonly ConcurrentDictionary<ProjectionFutureId, DateTimeOffset> _refused = new();
    long _checkedAt;
    volatile bool _hasSeenNoneParked;

    /// <summary>
    /// Refuses a projection that writes with revision checks while it has parked futures.
    /// </summary>
    /// <param name="projection">The projection about to write.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="FencedWriteNotSupportedException">The projection has parked futures.</exception>
    internal async Task ThrowIfParkedBesideRevisionChecks(IProjection projection)
    {
        if (_hasSeenNoneParked || !projection.SupportsFencedGlobalWrites || !ProjectionFutureParkingFloor.IsReached(releases))
        {
            return;
        }

        if (await futures.GetParkedCount() > 0)
        {
            throw new FencedWriteNotSupportedException($"projection '{projection.Identifier}' has parked futures; clear them before it can be written with revision checks");
        }

        // This projection is refused as soon as it has a pending future, so none can be parked later. A cap of zero parks a future at once,
        // without it being seen as pending, so the count must then be read for every event.
        _hasSeenNoneParked = options is not { PendingCap: 0 };
    }

    /// <summary>
    /// Starts the interval until the futures are read again, because a read found none pending.
    /// </summary>
    internal void NonePending() => Interlocked.Exchange(ref _checkedAt, tracker.Now.UtcTicks);

    /// <summary>
    /// Checks whether the futures should be read although none are known to be pending, because another caller may have made parked ones pending again.
    /// </summary>
    /// <returns>True at most once per interval; otherwise false.</returns>
    /// <remarks>
    /// At or above the parking release floor, an active pipeline with nothing pending reads the grain once per ReprobeInterval,
    /// even with parking off, because another caller can still make previously parked futures pending again.
    /// </remarks>
    internal bool ShouldReadAgain()
    {
        if (options is null)
        {
            return false;
        }

        var now = tracker.Now.UtcTicks;
        var checkedAt = Interlocked.Read(ref _checkedAt);
        return now - checkedAt >= options.ReprobeInterval.Ticks &&
            Interlocked.CompareExchange(ref _checkedAt, now, checkedAt) == checkedAt &&
            ProjectionFutureParkingFloor.IsReached(releases);
    }

    /// <summary>
    /// Reports the futures that were not resolved, the oldest first and at most one batch. A failure never fails the event.
    /// </summary>
    /// <param name="projection">The projection the futures wait for.</param>
    /// <param name="context">The <see cref="ProjectionEventContext"/> of the event that was handled.</param>
    /// <param name="pass">The last <see cref="FuturesPass"/>, which resolved nothing more.</param>
    /// <returns>Awaitable task.</returns>
    internal async Task Report(IProjection projection, ProjectionEventContext context, FuturesPass pass)
    {
        ForgetThoseNoLongerWaiting(pass.View);

        // During a replay, and when a replay retries an event, the parent may still come.
        if (pass.NotResolved.Count == 0 ||
            options is not { ParkingEnabled: true } parking ||
            context.IsReplayRetry ||
            context.Event.Context.ObservationState.HasFlag(EventObservationState.Replay) ||
            !ProjectionFutureParkingFloor.IsReached(releases))
        {
            return;
        }

        var now = tracker.Now;
        var reportable = pass.View.Futures
            .Where(future => pass.NotResolved.TryGetValue(future.Id, out var reason) && CanBeReported(future, reason, parking, now))
            .OrderBy(future => future.Created)
            .ThenBy(future => future.Event.Context.SequenceNumber.Value)
            .Take(parking.ReadmitBatchSize)
            .ToArray();
        foreach (var future in reportable)
        {
            if (!await TryReport(future, pass.NotResolved[future.Id], projection.EventSequenceId))
            {
                // The next one would most likely be refused as well, and the event waits for each answer.
                _refused[future.Id] = now;
                return;
            }

            _refused.TryRemove(future.Id, out _);
        }
    }

    bool CanBeReported(ProjectionFuture future, ParkReason reason, Configuration.ProjectionFutures parking, DateTimeOffset now) =>
        (reason != ParkReason.RetryFailedAfterAge || now - future.Created >= parking.ParkAge) &&
        (!_refused.TryGetValue(future.Id, out var refusedAt) || now - refusedAt >= parking.ReprobeInterval);

    async Task<bool> TryReport(ProjectionFuture future, ParkReason reason, EventSequenceId current)
    {
        try
        {
            return reason == ParkReason.RetryFailedAfterAge
                ? await futures.ReportRetryFailed(future.Id, current)
                : await futures.ReportNotApplicable(future.Id, reason, current);
        }
        catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
        {
            // The future is still pending, so nothing is lost by leaving it for a later event.
            logger.FailedReportingFuture(future.Id, future.Event.Context.SequenceNumber, future.ProjectionId, exception.GetType().Name);
            return false;
        }
    }

    void ForgetThoseNoLongerWaiting(ProjectionFuturesView view)
    {
        if (_refused.IsEmpty)
        {
            return;
        }

        var waiting = view.Futures.Select(future => future.Id).ToHashSet();
        foreach (var futureId in _refused.Keys.Where(futureId => !waiting.Contains(futureId)))
        {
            _refused.TryRemove(futureId, out _);
        }
    }
}
