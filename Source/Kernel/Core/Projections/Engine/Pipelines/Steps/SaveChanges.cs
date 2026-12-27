// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Changes;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps;

/// <summary>
/// Represents an implementation of <see cref="ICanPerformProjectionPipelineStep"/> that saves changes.
/// </summary>
public partial class SaveChanges : ICanPerformProjectionPipelineStep
{
    readonly ISink _sink;
    readonly IChangesetStorage _changesetStorage;
    readonly bool _guardWritesOnWatermark;
    readonly ILogger<SaveChanges> _logger;
    readonly IProjectionFuturesStore? _projectionFutures;
    readonly ReadModelContainerName? _changesetContainer;
    readonly ConcurrentDictionary<ExactlyOnceWrite, Lazy<Task<bool>>> _sinkCapabilities = new();
    int _reportedSinkCannotWriteExactlyOnce;

    /// <summary>
    /// Initializes a new instance of the <see cref="SaveChanges"/> class.
    /// </summary>
    /// <param name="sink"><see cref="ISink"/> to use.</param>
    /// <param name="changesetStorage"><see cref="IChangesetStorage"/> for storing changesets as they occur.</param>
    /// <param name="guardWritesOnWatermark">Whether a write may be made conditional on advancing the read model's watermark.</param>
    /// <param name="logger"><see cref="ILogger{T}"/> for logging.</param>
    /// <param name="projectionFutures">The persisted futures to acknowledge after successful writes.</param>
    /// <param name="changesetContainer">The container changesets are recorded under, when it is not the read model's own container - as for a materialization generation's destination.</param>
    public SaveChanges(ISink sink, IChangesetStorage changesetStorage, bool guardWritesOnWatermark, ILogger<SaveChanges> logger, IProjectionFutures? projectionFutures = null, ReadModelContainerName? changesetContainer = null)
        : this(projectionFutures is null ? null : new ProjectionFuturesStore(projectionFutures), sink, changesetStorage, guardWritesOnWatermark, logger, changesetContainer)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SaveChanges"/> class.
    /// </summary>
    /// <param name="futuresStore">The persisted futures to acknowledge after successful writes.</param>
    /// <param name="sink"><see cref="ISink"/> to use.</param>
    /// <param name="changesetStorage"><see cref="IChangesetStorage"/> for storing changesets as they occur.</param>
    /// <param name="guardWritesOnWatermark">Whether a write may be made conditional on advancing the read model's watermark.</param>
    /// <param name="logger"><see cref="ILogger{T}"/> for logging.</param>
    /// <param name="changesetContainer">The container changesets are recorded under, when it is not the read model's own container - as for a materialization generation's destination.</param>
    internal SaveChanges(IProjectionFuturesStore? futuresStore, ISink sink, IChangesetStorage changesetStorage, bool guardWritesOnWatermark, ILogger<SaveChanges> logger, ReadModelContainerName? changesetContainer = null)
    {
        _sink = sink;
        _changesetStorage = changesetStorage;
        _guardWritesOnWatermark = guardWritesOnWatermark;
        _logger = logger;
        _projectionFutures = futuresStore;
        _changesetContainer = changesetContainer;
    }

    /// <summary>
    /// Gets the <see cref="ProjectionWatchGate"/> telling whether the projection is watched; defaults to a gate that is never open.
    /// </summary>
    internal ProjectionWatchGate WatchGate { get; init; } = ProjectionWatchGate.Closed;

    /// <summary>
    /// Gets the authoritative watch probe to use when the local gate is not open.
    /// </summary>
    internal Func<Task<bool>>? AnyoneWatching { get; init; }

    /// <inheritdoc/>
    public async ValueTask<ProjectionEventContext> Perform(IProjection projection, ProjectionEventContext context)
    {
        if (NothingToSave(context))
        {
            return context;
        }

        GuardFencedFutures(projection, context);

        var pendingSavesToFold = FoldPendingProperties(context);
        if (context.HasMainChanges && !await SaveMainChanges(projection, context, pendingSavesToFold))
        {
            return context;
        }

        if (!await ApplyPendingFutureSaves(context, pendingSavesToFold)) return context;
        if (context.ChildJoinMappings.Count > 0 && !HasFailedOwnPartition(context.FailedPartitions, context.Changeset, context.Key))
        {
            await SaveChildJoinParents(projection, context);
        }

        return context;
    }

    static void GuardFencedFutures(IProjection projection, ProjectionEventContext context)
    {
        // Futures are written outside the fenced write and would be stored again when it is retried, so they fail the partition instead.
        if (!projection.SupportsFencedGlobalWrites) return;
        if (context.DeferredFutures.Any() || context.HasPendingFutureSaves)
        {
            throw new FencedWriteNotSupportedException($"projection '{projection.Identifier}' produced futures");
        }
    }

    static PendingFutureSave[] FoldPendingProperties(ProjectionEventContext context)
    {
        if (!context.Changeset.HasChanges || !context.HasPendingFutureSaves) return [];

        // Fold only the property-only prefix. A later property update may address a child
        // created by an earlier queued save, so moving it into the main write would run it
        // before that child exists. Structural saves retain their separate, ordered writes.
        // So does a change the main changeset would drop, as it would be acknowledged without being saved.
        var collectionsWithChildOperations = context.Changeset.Changes.GetCollectionPathsWithChildOperations();
        var childrenAdded = context.Changeset.Changes.OfType<ChildAdded>().ToArray();
        var pendingSaves = context.PendingFutureSaves
            .TakeWhile(p => p.Changeset.Changes.All(c => c is PropertiesChanged<ExpandoObject> change &&
                !change.Differences.Any(difference => IsLostWhenFolded(difference, collectionsWithChildOperations, childrenAdded))))
            .Where(p => Equals(p.Key.Value, context.Key.Value))
            .ToArray();
        foreach (var pendingSave in pendingSaves)
        {
            foreach (var change in pendingSave.Changeset.Changes)
            {
                context.Changeset.Add(change);
            }
        }
        return pendingSaves;
    }

    /// <summary>
    /// Checks whether the main changeset would drop a difference, or give it to the wrong child.
    /// </summary>
    /// <remarks>
    /// One write cannot add a child to a collection, or remove one from it, and change another child in it, so the changeset drops
    /// that change. A change to the child being added becomes part of it instead. The changeset finds that child by collection
    /// and key only, so a child with the same key beneath another parent would get the change. It also sets the property on the
    /// added child itself, so a change to a child further down in it would end up there.
    /// </remarks>
    /// <param name="difference">The difference of the waiting change.</param>
    /// <param name="collectionsWithChildOperations">The collections the event adds children to or removes them from.</param>
    /// <param name="childrenAdded">The children the event adds.</param>
    /// <returns>True if the change has to be saved on its own.</returns>
    static bool IsLostWhenFolded(PropertyDifference difference, ISet<PropertyPath> collectionsWithChildOperations, ChildAdded[] childrenAdded)
    {
        if (!difference.ConflictsWithChildOperation(collectionsWithChildOperations)) return false;

        var indexers = difference.ArrayIndexers.All.ToArray();
        var receiver = childrenAdded.FirstOrDefault(child => indexers.Any(indexer =>
            indexer.ArrayProperty == child.ChildrenProperty &&
            indexer.IdentifierProperty == child.IdentifiedByProperty &&
            Equals(indexer.Identifier, child.Key)));
        return receiver?.ArrayIndexers.All.All(indexers.Contains) != true || CollectionHolding(difference) != receiver.ChildrenProperty;
    }

    static PropertyPath CollectionHolding(PropertyDifference difference)
    {
        var segments = difference.PropertyPath.Segments.ToArray();
        return PropertyPath.CreateFrom(segments[..(Array.FindLastIndex(segments, segment => segment is ArrayProperty) + 1)]);
    }

    static bool HasFailedOwnPartition(IEnumerable<FailedPartition> failedPartitions, IChangeset<AppendedEvent, ExpandoObject> changeset, Key key) =>
        FailureOfOwnPartition(failedPartitions, changeset, key) is not null;

    static FailedPartition? FailureOfOwnPartition(IEnumerable<FailedPartition> failedPartitions, IChangeset<AppendedEvent, ExpandoObject> changeset, Key key)
    {
        var ownPartition = changeset.Incoming is { } incoming ? incoming.Context.EventSourceId.Value : key.Value;
        return failedPartitions.FirstOrDefault(failure => Equals(failure.EventSourceId.Value, ownPartition) || Equals(failure.EventSourceId.Value, key.Value));
    }

    /// <summary>
    /// Fails the event that found a waiting change which could not be saved. The sink names the partition the change came from, and
    /// that partition has already handled its event: the change stays stored, and only a retry of this event saves it.
    /// </summary>
    /// <param name="context">The <see cref="ProjectionEventContext"/> for the event.</param>
    /// <param name="failure">The failure of the waiting change.</param>
    static void FailEvent(ProjectionEventContext context, FailedPartition failure)
    {
        var partition = (Key)context.Event.Context.EventSourceId;
        var sequenceNumber = context.Event.Context.SequenceNumber;
        if (context.FailedPartitions.All(failed => !Equals(failed.EventSourceId.Value, partition.Value) || failed.EventSequenceNumber > sequenceNumber))
        {
            context.AddFailedPartition(failure with { EventSourceId = partition, EventSequenceNumber = sequenceNumber });
        }
    }

    bool NothingToSave(ProjectionEventContext context)
    {
        // Don't save if the event was deferred or the key is permanently unresolvable
        if (context.IsDeferred || context.IsUnresolvable)
        {
            _logger.NotSavingDueToDeferred(context.Event.Context.SequenceNumber);
            return true;
        }

        if (!context.HasMainChanges && !context.HasPendingFutureSaves && context.ChildJoinMappings.Count == 0)
        {
            _logger.NotSaving(context.Event.Context.SequenceNumber);
            return true;
        }

        return false;
    }

    async Task<bool> SaveMainChanges(IProjection projection, ProjectionEventContext context, PendingFutureSave[] pendingSavesToFold)
    {
        _logger.SavingResult(context.Event.Context.SequenceNumber);

        var result = await ApplyMainChanges(projection, context);
        var failedPartitions = result.FailedPartitions;

        // A bulk flush may report partitions other than this event's. Every one is recorded, but only a failure
        // of this event's own partition stops the rest of the save: the other partitions' events are retried.
        foreach (var failedPartition in failedPartitions)
        {
            context.AddFailedPartition(failedPartition);
        }

        if (result.IsRefused || FailureOfWrite(context, failedPartitions, context.Changeset, context.Key) is not null)
        {
            return false;
        }

        if (result.IsSuperseded)
        {
            context.MarkSuperseded();
            _logger.NotSavingSupersededWrite(context.Event.Context.SequenceNumber);
            await ResolveSavedFutures(pendingSavesToFold);
            return true;
        }

        await ResolveSavedFutures(pendingSavesToFold);

        await StoreChangeset(projection, context);
        return true;
    }

    /// <summary>
    /// Stores the changeset for debugging. The read model is already written, so a failure here must not fail the event:
    /// delivering it again would apply its changes a second time.
    /// </summary>
    /// <param name="projection">The projection being handled.</param>
    /// <param name="context">The event context holding the changeset.</param>
    /// <returns>Awaitable task.</returns>
    async Task StoreChangeset(IProjection projection, ProjectionEventContext context)
    {
        try
        {
            await _changesetStorage.Save(
                _changesetContainer ?? projection.ReadModel.ContainerName,
                context.Key,
                context.Event.Context.EventType,
                context.Event.Context.SequenceNumber,
                context.Event.Context.CorrelationId,
                context.Changeset);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The warning names the projection, the event and the type of the failure only.
            _logger.StoringChangesetFailed(projection.Identifier, context.Event.Context.SequenceNumber, exception.GetType().FullName ?? exception.GetType().Name);
        }
    }

    /// <summary>
    /// Applies the main changes. Deliberately not async: a write without a cross-parent removal forwards
    /// the sink task directly. Only a child removal from all may need watch discovery.
    /// </summary>
    /// <param name="projection">The projection being handled.</param>
    /// <param name="context">The event context holding the changeset.</param>
    /// <returns>The outcome reported by the sink.</returns>
    Task<SinkWriteResult> ApplyMainChanges(IProjection projection, ProjectionEventContext context)
    {
        var gateIsOpen = WatchGate.IsOpen;
        var canDiscoverParents = gateIsOpen || AnyoneWatching is not null;
        if (canDiscoverParents && ChangesetChildRemovals.HasChildRemovalsFromAll(context.Changeset))
        {
            return gateIsOpen
                ? RecordAffectedParentsThenApply(projection, context)
                : CheckForWatchersThenApply(projection, context);
        }

        return ApplyToSink(projection, context);
    }

    async Task<SinkWriteResult> CheckForWatchersThenApply(IProjection projection, ProjectionEventContext context)
    {
        bool watching;
        try
        {
            watching = await AnyoneWatching!();
        }
        catch (Exception ex)
        {
            _logger.AskingWhetherWatchedFailed(ex, projection.Identifier);
            watching = true;
        }

        return watching
            ? await RecordAffectedParentsThenApply(projection, context)
            : await ApplyToSink(projection, context);
    }

    async Task<SinkWriteResult> ApplyToSink(IProjection projection, ProjectionEventContext context)
    {
        var mode = await WriteModeFor(projection, context);
        if (mode == SinkWriteMode.ExactlyOnceRootJoins)
        {
            return await _sink.ApplyRootJoinChanges(context.Key, context.Changeset, context.Event.Context.SequenceNumber, new(projection.Identifier, projection.EventSequenceId));
        }

        // A buffered write answers before it is made. Waiting changes are saved after this write and removed when that succeeds,
        // so its outcome has to be known first.
        if (context.SinkEvent is { } sinkEvent)
        {
            return await _sink.ApplyChangesFor(sinkEvent, context.Key, context.Changeset, context.Event.Context.SequenceNumber, mode, immediately: context.HasPendingFutureSaves);
        }

        return context.HasPendingFutureSaves
            ? await _sink.ApplyChangesImmediatelyWithResult(context.Key, context.Changeset, context.Event.Context.SequenceNumber, mode)
            : await _sink.ApplyChangesWithResult(context.Key, context.Changeset, context.Event.Context.SequenceNumber, mode);
    }

    async Task<SinkWriteResult> RecordAffectedParentsThenApply(IProjection projection, ProjectionEventContext context)
    {
        foreach (var removal in context.Changeset.Changes.OfType<ChildRemovedFromAll>())
        {
            context.AddAffectedParentKeys(await _sink.FindKeysHoldingChild(removal));
        }

        return await ApplyToSink(projection, context);
    }

    async Task<bool> ApplyPendingFutureSaves(ProjectionEventContext context, PendingFutureSave[] foldedSaves)
    {
        if (!context.HasPendingFutureSaves) return true;

        var failedKeys = new HashSet<object>();
        var foldedSet = new HashSet<PendingFutureSave>(foldedSaves);
        foreach (var pendingSave in context.PendingFutureSaves.Where(p => !foldedSet.Contains(p)))
        {
            // Later changes for this root were computed from the earlier queued state.
            // Keep them persisted for retry rather than applying them without that state.
            if (failedKeys.Contains(pendingSave.Key.Value)) continue;
            var (applied, refused) = await ApplyPendingFutureSave(context, pendingSave);
            if (refused) return false;
            if (!applied) failedKeys.Add(pendingSave.Key.Value);
        }

        return true;
    }

    async Task<(bool Applied, bool Refused)> ApplyPendingFutureSave(ProjectionEventContext context, PendingFutureSave pendingSave)
    {
        var result = context.SinkEvent is { } sinkEvent
            ? await _sink.ApplyChangesFor(sinkEvent, pendingSave.Key, pendingSave.Changeset, context.Event.Context.SequenceNumber, SinkWriteMode.Always, immediately: true)
            : SinkWriteResult.Applied((await _sink.ApplyChangesImmediately(pendingSave.Key, pendingSave.Changeset, context.Event.Context.SequenceNumber, SinkWriteMode.Always)).ToArray());
        var failedPartitions = result.FailedPartitions;
        foreach (var failedPartition in failedPartitions)
        {
            context.AddFailedPartition(failedPartition);
        }

        if (result.IsRefused) return (false, true);
        if (FailureOfWrite(context, failedPartitions, pendingSave.Changeset, pendingSave.Key) is { } failure)
        {
            if (context.SinkEvent is null) FailEvent(context, failure);
            return (false, context.SinkEvent is not null);
        }

        await ResolveSavedFuture(pendingSave);
        return (true, false);
    }

    static FailedPartition? FailureOfWrite(ProjectionEventContext context, IEnumerable<FailedPartition> failures, IChangeset<AppendedEvent, ExpandoObject> changeset, Key key) =>
        context.SinkEvent is { } sinkEvent
            ? failures.FirstOrDefault(failure => Equals(failure.EventSourceId.Value, sinkEvent.Partition.Value))
            : FailureOfOwnPartition(failures, changeset, key);
    }

    async Task ResolveSavedFutures(IEnumerable<PendingFutureSave> pendingSaves)
    {
        foreach (var pendingSave in pendingSaves)
        {
            await ResolveSavedFuture(pendingSave);
        }
    }

    async Task ResolveSavedFuture(PendingFutureSave pendingSave)
    {
        if (pendingSave.FutureId is { } futureId)
        {
            await _projectionFutures!.ResolveFuture(futureId);
        }
    }

    /// <summary>
    /// Decides whether this write may be made conditional on advancing the read model's last handled event
    /// sequence number.
    /// </summary>
    /// <param name="projection">The <see cref="IProjection"/> being saved for.</param>
    /// <param name="context">The <see cref="ProjectionEventContext"/> for the event.</param>
    /// <returns>The <see cref="SinkWriteMode"/> to write with.</returns>
    /// <remarks>
    /// Only a projection whose every event resolves its document key to the event's own event source id has a
    /// monotonic per-document stream; anything that collapses event sources onto one document — a join, a constant
    /// key, a parent hierarchy — is deliberately written out of order and would lose events to the guard. The
    /// event that creates the instance is written unconditionally: there is no document to compare a watermark
    /// against, and a guarded write never inserts. On a redelivery of that same creating event the instance is
    /// already there, so the write is guarded and correctly does nothing.
    /// </remarks>
    async Task<SinkWriteMode> WriteModeFor(IProjection projection, ProjectionEventContext context)
    {
        // Several namespaces write one global instance, so its sequence numbers are not comparable; the revision it was read at is.
        if (projection.SupportsFencedGlobalWrites)
        {
            return SinkWriteMode.FencedGlobal;
        }

        // A document several event sources write cannot be guarded by its own watermark: a retried partition arrives below
        // it. Those writes are made exactly once per event, by recording what was applied per partition with the write.
        if (_guardWritesOnWatermark && (projection.SupportsExactlyOnceWrites || projection.SupportsExactlyOnceJoinWrites))
        {
            var rootJoins = projection.SupportsExactlyOnceJoinWrites;
            if (await SinkCanGuaranteeExactlyOnce(rootJoins ? ExactlyOnceWrite.RootJoins : ExactlyOnceWrite.Document))
            {
                return rootJoins ? SinkWriteMode.ExactlyOnceRootJoins : SinkWriteMode.ExactlyOnce;
            }

            // A sink that cannot do it is reported, loudly and once, instead of silently writing as before.
            if (Interlocked.Exchange(ref _reportedSinkCannotWriteExactlyOnce, 1) == 0)
            {
                _logger.SinkCannotWriteExactlyOnce(
                    projection.Identifier,
                    rootJoins ? "writes a root and its joins as one cycle" : "collapses several event sources onto one read model document",
                    $"{_sink.TypeId}",
                    rootJoins ? "avoid root joins" : "avoid collapsing event sources");
            }

            if (!rootJoins || projection.SupportsExactlyOnceWrites)
            {
                return SinkWriteMode.Always;
            }
        }

        return _guardWritesOnWatermark && projection.IsEventSourceKeyed && !context.IsNewInstance
            ? SinkWriteMode.OnlyWhenAdvancingWatermark
            : SinkWriteMode.Always;
    }

    async Task<bool> SinkCanGuaranteeExactlyOnce(ExactlyOnceWrite write)
    {
        // Only an answer is remembered. Asking again after a failure is what lets the retried event through.
        var check = _sinkCapabilities.GetOrAdd(write, static (kind, sink) => new(() => sink.CanGuaranteeExactlyOnceWrites(kind)), _sink);
        try
        {
            return await check.Value;
        }
        catch
        {
            _sinkCapabilities.TryRemove(new KeyValuePair<ExactlyOnceWrite, Lazy<Task<bool>>>(write, check));
            throw;
        }
    }
}
