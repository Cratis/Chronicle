// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Releases;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps;

/// <summary>
/// Represents an implementation of <see cref="ICanPerformProjectionPipelineStep"/> that stores deferred futures.
/// </summary>
public class StoreFutures : ICanPerformProjectionPipelineStep
{
    readonly IProjectionFuturesStore _projectionFutures;
    readonly ProjectionFuturesTracker _futuresTracker;
    readonly ILogger<StoreFutures> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="StoreFutures"/> class.
    /// </summary>
    /// <param name="projectionFutures"><see cref="IProjectionFutures"/> for managing futures.</param>
    /// <param name="futuresTracker"><see cref="ProjectionFuturesTracker"/> shared with the <see cref="ResolveFutures"/> step.</param>
    /// <param name="logger"><see cref="ILogger"/> for logging.</param>
    public StoreFutures(IProjectionFutures projectionFutures, ProjectionFuturesTracker futuresTracker, ILogger<StoreFutures> logger)
        : this(futuresTracker, new ProjectionFuturesStore(projectionFutures), logger)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="StoreFutures"/> class.
    /// </summary>
    /// <param name="futuresTracker"><see cref="ProjectionFuturesTracker"/> shared with the <see cref="ResolveFutures"/> step.</param>
    /// <param name="futuresStore"><see cref="IProjectionFuturesStore"/> for managing futures.</param>
    /// <param name="logger"><see cref="ILogger"/> for logging.</param>
    internal StoreFutures(ProjectionFuturesTracker futuresTracker, IProjectionFuturesStore futuresStore, ILogger<StoreFutures> logger)
    {
        _projectionFutures = futuresStore;
        _futuresTracker = futuresTracker;
        _logger = logger;
    }

    /// <summary>Gets the release observations used to gate references.</summary>
    internal IClusterReleases? ClusterReleases { get; init; }

    /// <summary>Gets the parking settings, or null when futures are never parked.</summary>
    internal Configuration.ProjectionFutures? Parking { get; init; }

    /// <inheritdoc/>
    public async ValueTask<ProjectionEventContext> Perform(IProjection projection, ProjectionEventContext context)
    {
        if (context.IsUnresolvable || !context.DeferredFutures.Any())
        {
            return context;
        }

        using var logScope = _logger.BeginFuturesScope(context.Event.Context, projection.Identifier);

        // Store any deferred futures that were created during processing
        var useReferences = ProjectionFutureReferenceFloor.IsReached(ClusterReleases);
        var pending = 0;
        foreach (var deferred in context.DeferredFutures)
        {
            // A replay after a revision defers the same event again under the future already stored for it.
            _futuresTracker.View.DropAttempts(deferred.Event.Context.SequenceNumber);
            var payload = deferred with { EventSequenceId = projection.EventSequenceId };
            if (context.IsReplayRetry)
            {
                // Only the future needs the existing replay flag on the grain call and in storage.
                var @event = payload.Event;
                payload = payload with { Event = @event with { Context = @event.Context.WithState(@event.Context.ObservationState | EventObservationState.Replay) } };
            }

            var future = useReferences ? ProjectionFutureReference.From(payload, projection.EventSequenceId) : payload;
            try
            {
                pending = await Add(projection, future);
            }
            catch (ProjectionFutureReferencesNotSupportedByCluster)
            {
                // The grain's silo has seen a membership change this one has not. Use the form of a mixed cluster.
                useReferences = false;
                pending = await Add(projection, payload);
            }

            if (pending > 0)
            {
                _futuresTracker.HasPending = true;
            }
            _logger.StoredFuture(future.Id, future.ProjectionId);
        }

        await EnforcePendingCap(projection, pending, context.IsReplayRetry || context.Event.Context.ObservationState.HasFlag(EventObservationState.Replay));
        return context;
    }

    async Task EnforcePendingCap(IProjection projection, int pending, bool isReplay)
    {
        if (isReplay)
        {
            return;
        }

        if (Parking is not { ParkingEnabled: true } parking || pending <= parking.PendingCap || !ProjectionFutureParkingFloor.IsReached(ClusterReleases))
        {
            return;
        }

        try
        {
            await _projectionFutures.EnforcePendingCap(projection.EventSequenceId);
        }
        catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
        {
            // The deferred futures are stored, so the event must not fail because older ones could not be parked.
            _logger.FailedEnforcingPendingCap(projection.Identifier, exception.GetType().Name);
        }
    }

    Task<int> Add(IProjection projection, ProjectionFuture future) =>
        projection.GenerationDelivery == EventGenerationDelivery.Pinned
            ? _projectionFutures.AddPinnedFuture(future)
            : _projectionFutures.AddFuture(future);
}
