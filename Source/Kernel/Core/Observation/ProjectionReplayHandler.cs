// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Projections.Engine.Pipelines;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Monads;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Represents an implementation of <see cref="ICanHandleReplayForObserver"/> for projections.
/// </summary>
/// <param name="projections"><see cref="IProjectionsManager"/> for managing projections.</param>
/// <param name="grainFactory"><see cref="IGrainFactory"/> for creating grains.</param>
/// <param name="storage"><see cref="IStorage"/> for working with storage.</param>
/// <param name="projectionPipelineManager"><see cref="IProjectionPipelineManager"/> for managing projection pipelines.</param>
/// <param name="options">The <see cref="IOptions{TOptions}"/> for <see cref="Configuration.ChronicleOptions"/>.</param>
/// <param name="logger">The logger.</param>
public class ProjectionReplayHandler(
    IProjectionsManager projections,
    IGrainFactory grainFactory,
    IStorage storage,
    IProjectionPipelineManager projectionPipelineManager,
    IOptions<Configuration.ChronicleOptions> options,
    ILogger<ProjectionReplayHandler> logger) : ICanHandleReplayForObserver
{
    readonly LocalProjectionReplays _localReplays = LocalProjectionReplays.For(projectionPipelineManager);

    enum ReplayOperation
    {
        Begin = 0,
        Resume = 1,
        Close = 2,
        IgnoreLocal = 3
    }

    /// <inheritdoc/>
    public async Task<Result<ICanHandleReplayForObserver.Error>> BeginReplayFor(ObserverDetails observerDetails) => await DoWorkOnPipeline(
        observerDetails,
        ReplayOperation.Begin,
        async projection =>
        {
            var namespaceStorage = storage.GetEventStore(observerDetails.Key.EventStore).GetNamespace(observerDetails.Key.Namespace);
            var replayManager = grainFactory.GetReadModelReplayManager(
                observerDetails.Key.EventStore,
                observerDetails.Key.Namespace,
                projection.ReadModel.Identifier);
            await replayManager.ApplyRetentionPolicy(await VersionsToKeepFor(observerDetails));
            var replayContexts = namespaceStorage.ReplayContexts;
            var type = new ReadModelType(projection.ReadModel.Identifier, projection.ReadModel.LatestGeneration);
            return observerDetails.ReplayJobId is Guid replayJobId
                ? await replayContexts.Establish(type, projection.ReadModel.ContainerName, replayJobId)
                : await replayContexts.Establish(type, projection.ReadModel.ContainerName);
        },
        async (pipeline, _, context) =>
        {
            await pipeline.BeginReplay(context);
            return Result<ICanHandleReplayForObserver.Error>.Success();
        });

    /// <inheritdoc/>
    public async Task<Result<ICanHandleReplayForObserver.Error>> ResumeReplayFor(ObserverDetails observerDetails) => await DoWorkOnPipeline(
        observerDetails,
        ReplayOperation.Resume,
        async projection =>
        {
            var namespaceStorage = storage.GetEventStore(observerDetails.Key.EventStore).GetNamespace(observerDetails.Key.Namespace);
            return await namespaceStorage.ReplayContexts.TryGet(projection.ReadModel.Identifier);
        },
        async (pipeline, _, context) =>
        {
            await pipeline.ResumeReplay(context);
            return Result<ICanHandleReplayForObserver.Error>.Success();
        });

    /// <inheritdoc/>
    public async Task<Result<ICanHandleReplayForObserver.Error>> EndReplayFor(ObserverDetails observerDetails) => await DoWorkOnPipeline(
        observerDetails,
        ReplayOperation.Close,
        async projection =>
        {
            var namespaceStorage = storage.GetEventStore(observerDetails.Key.EventStore).GetNamespace(observerDetails.Key.Namespace);
            return await namespaceStorage.ReplayContexts.TryGet(projection.ReadModel.Identifier);
        },
        async (pipeline, projection, context) =>
        {
            var failedPartitions = (await pipeline.EndReplay(context)).ToArray();
            await ProjectionBulkFailures.Record(grainFactory, observerDetails, failedPartitions);
            if (failedPartitions.Length > 0)
            {
                return ICanHandleReplayForObserver.Error.Unknown;
            }

            var namespaceStorage = storage.GetEventStore(observerDetails.Key.EventStore).GetNamespace(observerDetails.Key.Namespace);
            var replayManager = grainFactory.GetReadModelReplayManager(observerDetails.Key.EventStore, observerDetails.Key.Namespace, projection.ReadModel.Identifier);
            await replayManager.Replayed(observerDetails.Key.ObserverId, context);

            // Nothing can revert a kernel-owned read model, so the generation this replay superseded has no use.
            // Keeping it, as is done for what an application owns, leaves one more collection behind per replay.
            if (await IsKernelOwned(observerDetails))
            {
                await replayManager.ApplyRetentionPolicy(0);
            }

            await namespaceStorage.ReplayContexts.Evict(projection.ReadModel.Identifier);
            return Result<ICanHandleReplayForObserver.Error>.Success();
        },

        // The context is gone because another silo has already ended this replay and promoted the read model. This
        // silo's sink is still writing to the replay container, which nothing reads any more - it has to stop.
        pipeline => pipeline.LeaveReplay());

    /// <inheritdoc/>
    public Task<Result<ICanHandleReplayForObserver.Error>> AbandonReplayFor(ObserverDetails observerDetails) =>
        AbandonReplayFor(observerDetails, mayCloseLocalReplay: true);

    /// <inheritdoc/>
    public async Task<Result<ICanHandleReplayForObserver.Error>> AbandonReplayFor(ObserverDetails observerDetails, bool mayCloseLocalReplay) => await DoWorkOnPipeline(
        observerDetails,
        mayCloseLocalReplay ? ReplayOperation.Close : ReplayOperation.IgnoreLocal,
        async projection =>
        {
            var namespaceStorage = storage.GetEventStore(observerDetails.Key.EventStore).GetNamespace(observerDetails.Key.Namespace);
            return await namespaceStorage.ReplayContexts.TryGet(projection.ReadModel.Identifier);
        },
        async (pipeline, projection, context) =>
        {
            var callerJobId = observerDetails.ReplayJobId;
            if (mayCloseLocalReplay && (callerJobId is null || context.ReplayJobId is null || context.ReplayJobId == callerJobId))
            {
                await Abandon(pipeline);
            }

            var namespaceStorage = storage.GetEventStore(observerDetails.Key.EventStore).GetNamespace(observerDetails.Key.Namespace);
            if (callerJobId is null)
            {
                if (mayCloseLocalReplay) await namespaceStorage.ReplayContexts.Evict(projection.ReadModel.Identifier);
            }
            else
            {
                var expectedReplayJobId = mayCloseLocalReplay && context.ReplayJobId is null ? null : callerJobId;
                await namespaceStorage.ReplayContexts.Evict(projection.ReadModel.Identifier, expectedReplayJobId);
            }

            return Result<ICanHandleReplayForObserver.Error>.Success();
        },

        // Another silo has already evicted the context; this silo still has to stop writing to the replay container.
        mayCloseLocalReplay ? Abandon : null);

    /// <inheritdoc/>
    public async Task<Result<ICanHandleReplayForObserver.Error>> FlushReplayFor(ObserverDetails observerDetails)
    {
        if (!CanHandle(observerDetails)) return ICanHandleReplayForObserver.Error.CannotHandle;

        var key = observerDetails.Key;
        var reservation = _localReplays.Find(key);
        var owner = reservation?.MatchesOperation(observerDetails.ReplayJobId) == true ? reservation : null;
        var stopped = false;
        var drained = false;
        try
        {
            var binding = FindSessionBinding(key, reservation, owner);
            if (binding is null)
            {
                logger.ProjectionMissing(key);
                return ICanHandleReplayForObserver.Error.Unknown;
            }

            if (!await MatchesPersistedReplay(observerDetails, binding, reservation)) return ICanHandleReplayForObserver.Error.CouldNotGetReplayContext;
            if (binding.Projection.Scope == ProjectionScope.Global) throw new GlobalProjectionReplayNotSupported();

            if (owner is not null)
            {
                stopped = true;
                await owner.StopDeliveries();
            }

            var failedPartitions = (await binding.Pipeline.EndBulk()).ToArray();
            await ProjectionBulkFailures.Record(grainFactory, observerDetails, failedPartitions);
            drained = failedPartitions.Length == 0;
            return drained ? Result<ICanHandleReplayForObserver.Error>.Success() : ICanHandleReplayForObserver.Error.Unknown;
        }
        catch (Exception ex) when (ex is not GlobalProjectionReplayNotSupported)
        {
            logger.Failed(ex, key.ObserverId, observerDetails.Type);
            return ICanHandleReplayForObserver.Error.Unknown;
        }
        finally
        {
            if (stopped && !drained && owner is not null) RestoreOwner(key, owner);
        }
    }

    /// <inheritdoc/>
    public Task<Result<ICanHandleReplayForObserver.Error>> BeginReplayPartitionFor(ObserverDetails observerDetails, Key partition) =>
        CheckPartitionReplay(observerDetails, partition);

    /// <inheritdoc/>
    public Task<Result<ICanHandleReplayForObserver.Error>> EndReplayPartitionFor(ObserverDetails observerDetails, Key partition) =>
        CheckPartitionReplay(observerDetails);

    /// <inheritdoc/>
    public async Task<BulkFlushResult> FlushFor(ObserverDetails observerDetails) =>
        ProjectionBulkWindows.SingleResult(await FlushWindowsFor(observerDetails));

    /// <inheritdoc/>
    public async Task<IEnumerable<Storage.Sinks.FailedPartition>> EndBulkFor(ObserverDetails observerDetails, CancellationToken cancellationToken)
    {
        if (!CanHandle(observerDetails)) return [];

        var key = observerDetails.Key;
        var reservation = _localReplays.Find(key);
        var owner = reservation?.MatchesOperation(observerDetails.ReplayJobId) == true ? reservation : null;
        var pipelines = await FindBulkPipelines(observerDetails, reservation, owner);
        try
        {
            if (owner is not null) await owner.StopDeliveries().WaitAsync(cancellationToken);

            // Shutdown settles writes without promoting any container.
            return await ProjectionBulkWindows.End(pipelines, cancellationToken);
        }
        catch
        {
            if (owner is not null) RestoreOwner(key, owner);
            throw;
        }
    }

    /// <summary>Flushes the replay and ordinary projection windows without combining their tokens.</summary>
    /// <param name="observerDetails">The observer whose writes are flushed.</param>
    /// <returns>The result for each flushed window.</returns>
    /// <exception cref="ObserverFlushFailed">The replay is no longer accepting work, so its writes cannot be confirmed.</exception>
    internal async Task<BulkFlushResult[]> FlushWindowsFor(ObserverDetails observerDetails)
    {
        if (!CanHandle(observerDetails)) return [];

        var reservation = _localReplays.Find(observerDetails.Key);
        var owner = reservation?.MatchesOperation(observerDetails.ReplayJobId) == true ? reservation : null;
        var pipelines = await FindBulkPipelines(observerDetails, reservation, owner);
        using var checkpoint = owner?.EnterDelivery(null);
        if (owner is not null && checkpoint is null && observerDetails.ReplayJobId is not null) throw new ObserverFlushFailed();
        return await ProjectionBulkWindows.Flush(pipelines, grainFactory, observerDetails);
    }

    static bool CanHandle(ObserverDetails observerDetails) => observerDetails.Type == ObserverType.Projection;

    /// <summary>
    /// Leaves replay mode without writing anything the replay rebuilt to the read model's own container.
    /// </summary>
    /// <remarks>
    /// Leaving replay mode writes whatever is still held back to the read model's own container, which is wrong for an
    /// abandoned replay: that is partial state. Flushing it into the replay container first, while still in replay mode,
    /// leaves nothing to leak. Failed partitions of that flush describe a discarded container and are not recorded.
    /// </remarks>
    /// <param name="pipeline">The <see cref="IProjectionPipeline"/> to take out of replay mode.</param>
    /// <returns>Awaitable task.</returns>
    static async Task Abandon(IProjectionPipeline pipeline)
    {
        _ = await pipeline.EndBulk();
        await pipeline.LeaveReplay();
    }

    /// <summary>
    /// Takes the pipeline of a superseded replay out of replay mode, when the new replay uses another one.
    /// </summary>
    /// <remarks>
    /// Nothing else ends that session. While it is open its pipeline is preferred over the current one, so a later replay would
    /// rebuild the read model with the old definition. The two pipelines can share a sink, so this must happen before the new
    /// replay opens it. A resumed replay may already have results in that sink, from this silo or another, and ending the old
    /// session could change them, so it is refused instead. A new replay clears them anyway.
    /// </remarks>
    /// <param name="superseded">The reservation of the superseded replay.</param>
    /// <param name="binding">The pipeline of the new replay.</param>
    /// <param name="operation">How the new replay is opened.</param>
    /// <returns>Whether the new replay can take over.</returns>
    static async Task<bool> TryEndSupersededReplay(LocalProjectionReplays.Owner superseded, ProjectionPipelineBinding binding, ReplayOperation operation)
    {
        var pipeline = superseded.Binding.Pipeline;
        var isLeftOpen = !ReferenceEquals(pipeline, binding.Pipeline) && pipeline.IsPinned();
        if (isLeftOpen && operation == ReplayOperation.Resume) return false;

        await superseded.StopDeliveries();
        if (isLeftOpen) await Abandon(pipeline);
        return true;
    }

    static bool OtherReplay(ObserverDetails observer, ReplayContext context) =>
        observer.ReplayJobId is Guid caller && context.ReplayJobId is Guid job && caller != job;

    async Task<int> VersionsToKeepFor(ObserverDetails observerDetails) =>
        await IsKernelOwned(observerDetails) ? 0 : options.Value.ReadModels.ReplayedVersionsToKeep;

    async Task<bool> IsKernelOwned(ObserverDetails observerDetails)
    {
        var definitions = storage.GetEventStore(observerDetails.Key.EventStore).Projections;
        return await definitions.Has(observerDetails.Key.ObserverId.Value) &&
            (await definitions.Get(observerDetails.Key.ObserverId.Value)).IsKernelOwned;
    }

    async Task<Result<ICanHandleReplayForObserver.Error>> CheckPartitionReplay(ObserverDetails observerDetails, Key? partition = null)
    {
        await GlobalProjectionReplay.EnsureSupported(storage, observerDetails.Key, observerDetails.Type);
        if (!CanHandle(observerDetails))
        {
            return Result.Failed(ICanHandleReplayForObserver.Error.CannotHandle);
        }

        var projection = projectionPipelineManager.TryGetFor(observerDetails.Key.EventStore, observerDetails.Key.Namespace, observerDetails.Key.ObserverId, out var binding)
            ? binding.Projection
            : await projections.GetCurrent(observerDetails.Key.EventStore, observerDetails.Key.Namespace, observerDetails.Key.ObserverId);
        if (projection is null)
        {
            return Result.Failed(ICanHandleReplayForObserver.Error.Unknown);
        }

        if (projection.Scope == ProjectionScope.Global)
        {
            throw new GlobalProjectionReplayNotSupported();
        }

        if (partition is not null && projection.SupportsExactlyOnceJoinWrites)
        {
            if (binding is not null)
            {
                await binding.Pipeline.ClearAppliedPartition(partition);
            }
            else
            {
                var namespaceStorage = storage.GetEventStore(observerDetails.Key.EventStore).GetNamespace(observerDetails.Key.Namespace);
                var sink = await namespaceStorage.Sinks.GetWithoutProvisioning(projection.ReadModel);
                if (await sink.CanGuaranteeExactlyOnceWrites(ExactlyOnceWrite.RootJoins))
                {
                    await sink.ClearAppliedPartition(partition, new(projection.Identifier, projection.EventSequenceId));
                }
            }
        }

        return Result<ICanHandleReplayForObserver.Error>.Success();
    }

    void RestoreOwner(ObserverKey key, LocalProjectionReplays.Owner owner)
    {
        if (!owner.Reopen()) _localReplays.Release(key, owner);
    }

    ProjectionPipelineBinding? FindSessionBinding(ObserverKey key, LocalProjectionReplays.Owner? reservation, LocalProjectionReplays.Owner? owner)
    {
        if (owner is not null) return owner.Binding;
        if (reservation is not null && projectionPipelineManager.TryGetCurrent(key.EventStore, key.Namespace, key.ObserverId, out var current)) return current;
        return projectionPipelineManager.TryGetFor(key.EventStore, key.Namespace, key.ObserverId, out var binding) ? binding : null;
    }

    async Task<bool> MatchesPersistedReplay(ObserverDetails observer, ProjectionPipelineBinding binding, LocalProjectionReplays.Owner? reservation)
    {
        if (reservation is null || observer.ReplayJobId is null) return true;

        var key = observer.Key;
        var contexts = storage.GetEventStore(key.EventStore).GetNamespace(key.Namespace).ReplayContexts;
        var result = await contexts.TryGet(binding.ReadModel.Identifier);
        return result.TryGetResult(out var context) ? !OtherReplay(observer, context) : reservation.MatchesOperation(observer.ReplayJobId);
    }

    async Task<IEnumerable<IProjectionPipeline>> FindBulkPipelines(ObserverDetails observer, LocalProjectionReplays.Owner? reservation, LocalProjectionReplays.Owner? owner)
    {
        var key = observer.Key;
        if (observer.ReplayJobId is null) return ProjectionBulkWindows.For(projectionPipelineManager, key, owner).ToArray();

        var binding = FindSessionBinding(key, reservation, owner);
        if (binding is null) return [];
        if (!await MatchesPersistedReplay(observer, binding, reservation)) throw new ObserverFlushFailed();
        return [binding.Pipeline];
    }

    /// <summary>
    /// Ends the session of an earlier pipeline that no replay on this silo owns.
    /// </summary>
    /// <remarks>
    /// A replay that failed while it was opened, or a catch-up that never ended, leaves one. The writes of a bulk window belong
    /// to the live read model, so its failures are logged. They are not reported to the observer: it can be waiting for this
    /// replay to begin, and the replay writes those instances again. Those of a replay describe a discarded container.
    /// </remarks>
    /// <param name="key">The key of the observer whose session is ended.</param>
    /// <param name="pipeline">The pipeline that holds the session.</param>
    /// <returns>Awaitable task.</returns>
    async Task EndSessionLeftOpen(ObserverKey key, IProjectionPipeline pipeline)
    {
        if (pipeline.IsReplaying())
        {
            await Abandon(pipeline);
            return;
        }

        var failedPartitions = (await pipeline.EndBulk()).Count();
        if (failedPartitions > 0) logger.BulkWindowLeftOpenHadFailures(key, failedPartitions);
        await pipeline.LeaveReplay();
    }

    async Task<ProjectionPipelineBinding?> AcquireBinding(ObserverKey key, bool preferCurrent)
    {
        if (!preferCurrent) return await ProjectionPipelineLookup.GetFor(projections, projectionPipelineManager, key);
        if (projectionPipelineManager.TryGetCurrent(key.EventStore, key.Namespace, key.ObserverId, out var current)) return current;

        var projection = await projections.GetCurrent(key.EventStore, key.Namespace, key.ObserverId);
        return projection is null
            ? await ProjectionPipelineLookup.GetFor(projections, projectionPipelineManager, key)
            : await projectionPipelineManager.GetBindingFor(key.EventStore, key.Namespace, projection);
    }

    async Task<Result<ICanHandleReplayForObserver.Error>> DoWorkOnPipeline(
        ObserverDetails observerDetails,
        ReplayOperation operation,
        Func<IProjection, Task<Result<ReplayContext, GetContextError>>> getContext,
        Func<IProjectionPipeline, IProjection, ReplayContext, Task<Result<ICanHandleReplayForObserver.Error>>> doWork,
        Func<IProjectionPipeline, Task>? onMissingContext = null)
    {
        if (!CanHandle(observerDetails)) return ICanHandleReplayForObserver.Error.CannotHandle;

        var key = observerDetails.Key;
        var reservation = _localReplays.Find(key);
        if (operation == ReplayOperation.IgnoreLocal && reservation is not null) return Result<ICanHandleReplayForObserver.Error>.Success();

        var owner = reservation?.MatchesOperation(observerDetails.ReplayJobId) == true ? reservation : null;
        var opening = operation is ReplayOperation.Begin or ReplayOperation.Resume;
        var reservedHere = false;
        var stopped = false;
        var succeeded = false;
        try
        {
            if (operation == ReplayOperation.Begin && reservation is not null)
            {
                // Only the same identified, successfully admitted job may skip reopening its sink.
                if (observerDetails.ReplayJobId is Guid caller && reservation.JobId == caller && reservation.IsOpen)
                {
                    return Result<ICanHandleReplayForObserver.Error>.Success();
                }

                // The reservation is kept until the new owner takes over. If the takeover fails, the next one still finds this pipeline.
                await reservation.StopDeliveries();
                owner = null;
            }

            var binding = owner?.Binding ?? await AcquireBinding(key, preferCurrent: reservation is not null);

            // No replay owns this session, so it was left open. A new replay must not take over its pipeline.
            var leftOpen = operation == ReplayOperation.Begin && reservation is null && binding?.Pipeline.IsPinned() == true ? binding.Pipeline : null;
            if (leftOpen is not null) binding = await AcquireBinding(key, preferCurrent: true);
            if (binding is null)
            {
                logger.ProjectionMissing(key);
                return ICanHandleReplayForObserver.Error.ProjectionNotFound;
            }

            if (binding.Projection.Scope == ProjectionScope.Global) throw new GlobalProjectionReplayNotSupported();

            var getReplayContext = await getContext(binding.Projection);
            if (!getReplayContext.TryGetResult(out var replayContext))
            {
                if (onMissingContext is not null && (reservation is null || owner is not null))
                {
                    if (owner is not null)
                    {
                        stopped = true;
                        await owner.StopDeliveries();
                    }

                    await onMissingContext(binding.Pipeline);
                    if (owner is not null) _localReplays.Release(key, owner);
                    stopped = false;
                }

                return ICanHandleReplayForObserver.Error.CouldNotGetReplayContext;
            }

            if (OtherReplay(observerDetails, replayContext)) return ICanHandleReplayForObserver.Error.CouldNotGetReplayContext;
            if (opening && owner is null)
            {
                if (reservation is not null)
                {
                    if (!await TryEndSupersededReplay(reservation, binding, operation)) return ICanHandleReplayForObserver.Error.Failed;
                    _localReplays.Release(key, reservation);
                }

                if (leftOpen is not null && !ReferenceEquals(leftOpen, binding.Pipeline)) await EndSessionLeftOpen(key, leftOpen);

                owner = new(binding, observerDetails.ReplayJobId ?? replayContext.ReplayJobId);
                if (!_localReplays.Reserve(key, owner)) return ICanHandleReplayForObserver.Error.Failed;
                reservedHere = true;
            }

            if (owner is not null && !reservedHere)
            {
                stopped = true;
                await owner.StopDeliveries();
            }

            var result = await doWork(binding.Pipeline, binding.Projection, replayContext);
            succeeded = result.IsSuccess;
            if (succeeded && owner is not null)
            {
                if (opening) owner.Open();
                else _localReplays.Release(key, owner);
            }

            return result;
        }
        catch (Exception ex) when (ex is not GlobalProjectionReplayNotSupported)
        {
            logger.Failed(ex, key.ObserverId, observerDetails.Type);
            return ICanHandleReplayForObserver.Error.Failed;
        }
        finally
        {
            if (!succeeded && owner is not null)
            {
                if (reservedHere) _localReplays.Release(key, owner);
                else if (stopped) RestoreOwner(key, owner);
            }
        }
    }
}
