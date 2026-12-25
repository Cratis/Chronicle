// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Projections.Engine.Pipelines;

/// <summary>
/// Defines a system that can coordinate the effort around projections.
/// </summary>
public interface IProjectionPipeline
{
    /// <summary>
    /// Clears the applied position for the partition at this pipeline's destination before replay starts.
    /// </summary>
    /// <param name="partition">The observer partition.</param>
    /// <returns>The clear operation.</returns>
    Task ClearAppliedPartition(Key partition) => Task.CompletedTask;

    /// <summary>
    /// Notifies about the beginning of a replay.
    /// </summary>
    /// <param name="context">The <see cref="ReplayContext"/> for the replay.</param>
    /// <returns>Awaitable task.</returns>
    Task BeginReplay(ReplayContext context);

    /// <summary>
    /// Notifies about the resuming of a replay.
    /// </summary>
    /// <param name="context">The <see cref="ReplayContext"/> for the replay.</param>
    /// <returns>Awaitable task.</returns>
    Task ResumeReplay(ReplayContext context);

    /// <summary>
    /// Notifies about the end of a replay.
    /// </summary>
    /// <param name="context">The <see cref="ReplayContext"/> for the replay.</param>
    /// <returns>The partitions whose writes failed during the final flush.</returns>
    Task<IEnumerable<FailedPartition>> EndReplay(ReplayContext context);

    /// <summary>
    /// Stop treating writes as part of a replay that has already been ended elsewhere, without promoting anything.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    Task LeaveReplay();

    /// <summary>
    /// Begin bulk operation mode.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    Task BeginBulk();

    /// <summary>
    /// Join the sink's open bulk window, or begin one when none is open.
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    Task ResumeBulk();

    /// <summary>
    /// Drain the sink's buffered writes without closing its bulk window.
    /// </summary>
    /// <returns>The window identity and any buffered write failures.</returns>
    Task<BulkFlushResult> FlushBulk();

    /// <summary>
    /// End bulk operation mode.
    /// </summary>
    /// <returns>The partitions whose writes failed during the final flush.</returns>
    Task<IEnumerable<FailedPartition>> EndBulk();

    /// <summary>
    /// Ends the bulk window within the shutdown deadline.
    /// </summary>
    /// <param name="cancellationToken">The shared deadline token.</param>
    /// <returns>The failed or unknown partitions.</returns>
    Task<IEnumerable<FailedPartition>> EndBulk(CancellationToken cancellationToken) => EndBulk();

    /// <summary>
    /// Gets a counter that changes whenever the pipeline does work (handles events, prepares pages, enters replay or bulk).
    /// </summary>
    /// <remarks>
    /// The pipeline manager observes it to tell an idle pipeline from a busy one before releasing the idle one. Defaults to 0 for
    /// implementations that never report activity.
    /// </remarks>
    /// <returns>The activity counter.</returns>
    long GetActivity() => 0;

    /// <summary>
    /// Gets whether the pipeline has an open replay or bulk session whose buffered work still has to be flushed or drained.
    /// </summary>
    /// <remarks>A pinned pipeline is never released by the idle sweep, however long it has shown no activity.</remarks>
    /// <returns>True when the pipeline must stay discoverable.</returns>
    bool IsPinned() => false;

    /// <summary>
    /// Gets whether the pipeline is replaying, rebuilding its read model in the sink's replay container.
    /// </summary>
    /// <returns>True while a replay is open.</returns>
    bool IsReplaying() => false;

    /// <summary>
    /// Registers a callback that is invoked, after the session is marked open, whenever a replay or bulk session opens.
    /// </summary>
    /// <remarks>The pipeline manager uses it to make a swept pipeline discoverable again before the session's flush or drain looks for it.</remarks>
    /// <param name="onSessionOpened">The callback.</param>
    void ObserveSessions(Action onSessionOpened)
    {
    }

    /// <summary>
    /// Prepares the pipeline for a page of events that is about to be handled, one partition run at a time.
    /// </summary>
    /// <param name="events">The events of the page, in the order they will be handled.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// Called once per page before any of its events are handled. It is an optimization only: the default does nothing,
    /// and a failure is logged and ignored, so it must never be required for correct handling.
    /// </remarks>
    Task PreparePage(IReadOnlyList<AppendedEvent> events) => Task.CompletedTask;

    /// <summary>
    /// Discards optional read preparation owned by the completed page, without discarding pending writes.
    /// </summary>
    void ClearPreparedPage()
    {
    }

    /// <summary>
    /// Handles the event and coordinates everything according to the pipeline.
    /// </summary>
    /// <param name="event"><see cref="AppendedEvent"/> to handle.</param>
    /// <returns>The <see cref="ProjectionEventContext"/> with the result of processing.</returns>
    Task<ProjectionEventContext> Handle(AppendedEvent @event);

    /// <summary>
    /// Handles the event and projects it, with its writes stored before the returned task completes.
    /// </summary>
    /// <param name="event"><see cref="AppendedEvent"/> to handle.</param>
    /// <returns><see cref="ProjectionEventContext"/> for the event.</returns>
    /// <remarks>
    /// For a delivery whose position is saved when it is reported handled. Writes already held by an open bulk window
    /// are stored first, and their failures are reported on the context.
    /// </remarks>
    Task<ProjectionEventContext> HandleAndStore(AppendedEvent @event);

    /// <summary>
    /// Reads the current state of the given read model instances, waiting for any handling in progress to finish first.
    /// </summary>
    /// <param name="keys">The keys of the instances to read.</param>
    /// <returns>The state of every instance that exists; keys without an instance are left out.</returns>
    Task<IReadOnlyList<(Key Key, ExpandoObject State)>> ReadCurrent(IReadOnlyCollection<Key> keys) =>
        Task.FromResult<IReadOnlyList<(Key Key, ExpandoObject State)>>([]);
}
