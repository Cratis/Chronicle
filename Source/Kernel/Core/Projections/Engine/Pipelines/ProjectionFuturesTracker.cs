// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.Engine.Pipelines;

/// <summary>
/// Tracks, for a single projection pipeline, whether futures may be awaiting resolution so the
/// per-event futures grain call can be skipped when there is genuinely nothing pending.
/// </summary>
/// <remarks>
/// A single instance is shared between the <see cref="Steps.StoreFutures"/> and
/// <see cref="Steps.ResolveFutures"/> steps of one pipeline. <see cref="HasPending"/>
/// is only touched under the pipeline's handle lock; the futures cache is shared by concurrent striped handlers and is swapped as an immutable snapshot.
/// </remarks>
/// <param name="timeProvider">The <see cref="TimeProvider"/> that decides how long attempts are held, or null for the system time.</param>
public sealed class ProjectionFuturesTracker(TimeProvider? timeProvider = null)
{
    readonly TimeProvider _time = timeProvider ?? TimeProvider.System;
    ProjectionFuturesView _view = new(null, [], new());

    /// <summary>
    /// Gets or sets a value indicating whether futures may be pending resolution for the pipeline.
    /// </summary>
    /// <remarks>
    /// Starts <see langword="true"/> so a freshly created pipeline probes the durable futures state
    /// exactly once — futures stored by a previous pipeline instance (for example before a grain
    /// deactivation or a replay-driven pipeline eviction) survive in durable storage and must still
    /// be resolved. It is set to <see langword="false"/> only after resolution observes an empty
    /// futures store, so it can never report "none pending" while a future is actually stored.
    /// </remarks>
    public bool HasPending { get; set; } = true;

    /// <summary>
    /// Gets the stamp, futures and converted events last received, published as one immutable snapshot.
    /// </summary>
    /// <remarks>
    /// Striped handlers of one pipeline share this tracker and can refresh concurrently, so a refresh builds a new
    /// <see cref="ProjectionFuturesView"/> and swaps it in atomically; readers never see a stamp paired with another list.
    /// </remarks>
    public ProjectionFuturesView View => Volatile.Read(ref _view);

    /// <summary>
    /// Gets the <see cref="ProjectionFuturesStamp"/> of the futures last received, if any.
    /// </summary>
    public ProjectionFuturesStamp? Stamp => View.Stamp;

    /// <summary>
    /// Gets the futures last received.
    /// </summary>
    public IReadOnlyList<ProjectionFuture> Futures => View.Futures;

    /// <summary>
    /// Gets the converted event of each cached future, keyed by the future's identifier.
    /// </summary>
    /// <remarks>
    /// The cached events are shared between passes and events, so they are read only; content is cloned before it is handed to projection code.
    /// </remarks>
    public ConcurrentDictionary<ProjectionFutureId, AppendedEvent> Converted => View.Converted;

    /// <summary>
    /// Gets or sets a value indicating whether the futures grain cannot serve change-stamped reads, for example because
    /// an older silo hosts the activation.
    /// </summary>
    public bool StampUnsupported { get; set; }

    /// <summary>Gets the current time, as used for held attempts.</summary>
    internal DateTimeOffset Now => _time.GetUtcNow();

    /// <summary>
    /// Replaces the cached futures with a newly received list and carries over conversions and held attempts of futures still in it.
    /// </summary>
    /// <param name="stamp">The <see cref="ProjectionFuturesStamp"/> the list belongs to, or <see langword="null"/> when it cannot be reused.</param>
    /// <param name="futures">The futures received.</param>
    /// <returns>The <see cref="ProjectionFuturesView"/> built from exactly these futures, which the caller uses for its whole pass.</returns>
    public ProjectionFuturesView Update(ProjectionFuturesStamp? stamp, IEnumerable<ProjectionFuture> futures)
    {
        var list = futures.ToArray();
        var previousView = View;
        var previous = previousView.Converted;
        var converted = new ConcurrentDictionary<ProjectionFutureId, AppendedEvent>();
        foreach (var future in list)
        {
            if (previous.TryGetValue(future.Id, out var @event))
            {
                converted[future.Id] = @event;
            }
        }

        var view = new ProjectionFuturesView(stamp, list, converted);
        foreach (var future in list)
        {
            if (previousView.AttemptFor(future) is { } attempt)
            {
                view.Hold(future, attempt);
            }
        }

        Volatile.Write(ref _view, view);
        return view;
    }
}
