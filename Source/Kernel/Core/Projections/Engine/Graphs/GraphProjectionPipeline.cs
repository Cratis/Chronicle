// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Projections.Engine.Pipelines;
using Cratis.Chronicle.Projections.Engine.Pipelines.Steps;
using Cratis.Chronicle.Storage.Graphs;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging;
using EngineProjection = Cratis.Chronicle.Projections.Engine.IProjection;

namespace Cratis.Chronicle.Projections.Engine.Graphs;

/// <summary>
/// Represents an implementation of <see cref="IProjectionPipeline"/> for a projection that targets a graph.
/// </summary>
/// <remarks>
/// The pipeline reuses the observer, event routing, replay and failed partition handling of every projection. Where
/// the document pipeline folds an event into a changeset per read model key, this one turns it into the operations a
/// <see cref="IGraphSink"/> applies, with the event sequence number as watermark.
/// </remarks>
/// <param name="projection">The <see cref="EngineProjection"/> the pipeline is for.</param>
/// <param name="builder">The <see cref="GraphChangesetBuilder"/> that builds the operations for an event.</param>
/// <param name="sink">The <see cref="IGraphSink"/> to apply the operations to.</param>
/// <param name="handleLock">Per-projection lock that serializes <see cref="Handle"/> calls.</param>
/// <param name="objectComparer"><see cref="IObjectComparer"/> for the result context.</param>
/// <param name="logger"><see cref="ILogger{T}"/> for logging.</param>
public class GraphProjectionPipeline(
    EngineProjection projection,
    GraphChangesetBuilder builder,
    IGraphSink sink,
    ProjectionHandleLock handleLock,
    IObjectComparer objectComparer,
    ILogger<GraphProjectionPipeline> logger) : IProjectionPipeline
{
    long _activity;
    bool _sessionOpen;
    Action? _sessionOpened;

    /// <summary>
    /// Gets the callback that verifies the provenance of the graph payload route before the pipeline writes to it.
    /// </summary>
    internal Func<Task> VerifyProvenance { get; init; } = () => Task.CompletedTask;

    /// <inheritdoc/>
    public long GetActivity() => Interlocked.Read(ref _activity);

    /// <inheritdoc/>
    public bool IsPinned() => Volatile.Read(ref _sessionOpen);

    /// <inheritdoc/>
    public void ObserveSessions(Action onSessionOpened) => _sessionOpened = onSessionOpened;

    /// <inheritdoc/>
    public async Task BeginReplay(ReplayContext context)
    {
        await VerifyProvenance();
        Interlocked.Increment(ref _activity);
        OpenSession();
        await sink.BeginReplay(projection.Identifier, context);
    }

    /// <inheritdoc/>
    public async Task ResumeReplay(ReplayContext context)
    {
        await VerifyProvenance();
        Interlocked.Increment(ref _activity);
        OpenSession();
        await sink.ResumeReplay(projection.Identifier, context);
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<FailedPartition>> EndReplay(ReplayContext context)
    {
        await VerifyProvenance();
        Volatile.Write(ref _sessionOpen, false);
        return await sink.EndReplay(projection.Identifier, context);
    }

    /// <inheritdoc/>
    public Task LeaveReplay()
    {
        Volatile.Write(ref _sessionOpen, false);
        return sink.LeaveReplay(projection.Identifier);
    }

    /// <inheritdoc/>
    public Task BeginBulk()
    {
        Interlocked.Increment(ref _activity);
        OpenSession();
        return sink.BeginBulk();
    }

    /// <inheritdoc/>
    public Task ResumeBulk()
    {
        Interlocked.Increment(ref _activity);
        OpenSession();
        return sink.ResumeBulk();
    }

    /// <inheritdoc/>
    public Task<BulkFlushResult> FlushBulk() => sink.FlushBulk();

    /// <inheritdoc/>
    public Task<IEnumerable<FailedPartition>> EndBulk()
    {
        Volatile.Write(ref _sessionOpen, false);
        return sink.EndBulk();
    }

    /// <inheritdoc/>
    public async Task<ProjectionEventContext> Handle(AppendedEvent @event)
    {
        Interlocked.Increment(ref _activity);

        // Operations on one node or edge can come from events of many event sources, so handling is serialized per projection.
        using var handleScope = await handleLock.AcquireCoarse();
        await VerifyProvenance();
        @event = projection.ForProjection(@event);
        var context = ProjectionEventContext.Empty(objectComparer, @event);
        var (changeset, unresolvable) = await builder.BuildWithKeyResult(@event);
        if (unresolvable is UnusableTemporalKey unusable)
        {
            logger.TemporalKeyUnusable(projection.ReadModel.Identifier, context.EventType.Id, context.EventSequenceNumber, unusable.Property, unusable.SourceType, unusable.TargetType);
            context.MarkTemporalKeyUnusable();
            return context;
        }

        if (unresolvable is not null)
        {
            context.MarkKeyUnresolvable();
            return context;
        }

        if (!changeset.HasChanges)
        {
            logger.NothingToApply(@event.Context.SequenceNumber);
            return context;
        }

        foreach (var failedPartition in await sink.ApplyGraphChanges(changeset, @event.Context.SequenceNumber))
        {
            context.AddFailedPartition(failedPartition);
        }

        logger.AppliedOperations(changeset.Operations.Count, @event.Context.SequenceNumber);
        return context;
    }

    void OpenSession()
    {
        Volatile.Write(ref _sessionOpen, true);
        _sessionOpened?.Invoke();
    }
}
