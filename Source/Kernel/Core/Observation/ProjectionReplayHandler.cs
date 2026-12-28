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
            if (observerDetails.ReplayJobId is Guid callerJobId && context.ReplayJobId is Guid replayJobId && callerJobId != replayJobId)
            {
                return ICanHandleReplayForObserver.Error.CouldNotGetReplayContext;
            }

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
        mayCloseLocalReplay || observerDetails.ReplayJobId is null ? ReplayOperation.Close : ReplayOperation.IgnoreLocal,
        async projection =>
        {
            var namespaceStorage = storage.GetEventStore(observerDetails.Key.EventStore).GetNamespace(observerDetails.Key.Namespace);
            return await namespaceStorage.ReplayContexts.TryGet(projection.ReadModel.Identifier);
        },
        async (pipeline, projection, context) =>
        {
            var callerJobId = observerDetails.ReplayJobId;
            if (callerJobId is null || (mayCloseLocalReplay && (context.ReplayJobId is null || context.ReplayJobId == callerJobId)))
            {
                await Abandon(pipeline);
            }

            var namespaceStorage = storage.GetEventStore(observerDetails.Key.EventStore).GetNamespace(observerDetails.Key.Namespace);
            if (callerJobId is null)
            {
                await namespaceStorage.ReplayContexts.Evict(projection.ReadModel.Identifier);
            }
            else
            {
                var expectedReplayJobId = mayCloseLocalReplay && context.ReplayJobId is null ? null : callerJobId;
                await namespaceStorage.ReplayContexts.Evict(projection.ReadModel.Identifier, expectedReplayJobId);
            }

            return Result<ICanHandleReplayForObserver.Error>.Success();
        },

        // Another silo has already evicted the context; this silo still has to stop writing to the replay container.
        mayCloseLocalReplay || observerDetails.ReplayJobId is null ? Abandon : null);

    /// <inheritdoc/>
    public async Task<Result<ICanHandleReplayForObserver.Error>> FlushReplayFor(ObserverDetails observerDetails)
    {
        try
        {
            if (!CanHandle(observerDetails))
            {
                return ICanHandleReplayForObserver.Error.CannotHandle;
            }

            var owner = _localReplays.Find(observerDetails.Key);
            if (owner is not null && !owner.Matches(observerDetails.ReplayJobId)) return ICanHandleReplayForObserver.Error.Unknown;
            var binding = FindSessionBinding(observerDetails.Key, owner);
            if (binding is null)
            {
                logger.ProjectionMissing(observerDetails.Key);
                return ICanHandleReplayForObserver.Error.Unknown;
            }

            if (owner is not null) await owner.StopDeliveries();
            if (binding.Projection.Scope == ProjectionScope.Global)
            {
                throw new GlobalProjectionReplayNotSupported();
            }

            var failedPartitions = (await binding.Pipeline.EndBulk()).ToArray();
            await ProjectionBulkFailures.Record(grainFactory, observerDetails, failedPartitions);
            return failedPartitions.Length > 0
                ? ICanHandleReplayForObserver.Error.Unknown
                : Result<ICanHandleReplayForObserver.Error>.Success();
        }
        catch (Exception ex) when (ex is not GlobalProjectionReplayNotSupported)
        {
            logger.Failed(ex, observerDetails.Key.ObserverId, observerDetails.Type);
            return ICanHandleReplayForObserver.Error.Unknown;
        }
    }

    /// <inheritdoc/>
    public Task<Result<ICanHandleReplayForObserver.Error>> BeginReplayPartitionFor(ObserverDetails observerDetails, Key partition) =>
        CheckPartitionReplay(observerDetails, partition);

    /// <inheritdoc/>
    public Task<Result<ICanHandleReplayForObserver.Error>> EndReplayPartitionFor(ObserverDetails observerDetails, Key partition) =>
        CheckPartitionReplay(observerDetails);

    /// <inheritdoc/>
    public async Task<BulkFlushResult> FlushFor(ObserverDetails observerDetails)
    {
        if (!CanHandle(observerDetails)) return new(null, []);

        var owner = _localReplays.Find(observerDetails.Key);
        using var checkpoint = owner?.EnterDelivery(observerDetails.ReplayJobId);
        if (owner is not null && checkpoint is null) throw new ObserverFlushFailed();
        var binding = FindSessionBinding(observerDetails.Key, owner);
        if (binding is null) return new(null, []);

        var result = await binding.Pipeline.FlushBulk();
        await ProjectionBulkFailures.Record(grainFactory, observerDetails, result.FailedPartitions);
        return result;
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<Storage.Sinks.FailedPartition>> EndBulkFor(ObserverDetails observerDetails, CancellationToken cancellationToken)
    {
        if (!CanHandle(observerDetails)) return [];

        var owner = _localReplays.Find(observerDetails.Key);
        if (owner is not null && !owner.Matches(observerDetails.ReplayJobId)) throw new ObserverFlushFailed();
        var binding = FindSessionBinding(observerDetails.Key, owner);
        if (binding is null) return [];

        if (owner is not null) await owner.StopDeliveries().WaitAsync(cancellationToken);

        // Unlike replay finalization, shutdown must retain the sink and must not promote its container.
        return await binding.Pipeline.EndBulk(cancellationToken);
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

    ProjectionPipelineBinding? FindSessionBinding(ObserverKey key, LocalProjectionReplays.Owner? owner)
    {
        if (owner is not null) return owner.Binding;
        return projectionPipelineManager.TryGetFor(key.EventStore, key.Namespace, key.ObserverId, out var binding) ? binding : null;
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
        var owner = _localReplays.Find(key);
        if (owner is not null && operation != ReplayOperation.IgnoreLocal && !owner.Matches(observerDetails.ReplayJobId))
        {
            return ICanHandleReplayForObserver.Error.CouldNotGetReplayContext;
        }

        // Beginning twice would empty the owner's replay container a second time.
        if (owner is not null && operation == ReplayOperation.Begin)
        {
            return owner.IsOpen ? Result<ICanHandleReplayForObserver.Error>.Success() : ICanHandleReplayForObserver.Error.Failed;
        }

        try
        {
            var binding = owner?.Binding ?? await ProjectionPipelineLookup.GetFor(projections, projectionPipelineManager, key);
            if (binding is null)
            {
                logger.ProjectionMissing(key);
                return ICanHandleReplayForObserver.Error.ProjectionNotFound;
            }

            if (binding.Projection.Scope == ProjectionScope.Global) throw new GlobalProjectionReplayNotSupported();
            if (operation == ReplayOperation.IgnoreLocal && owner is not null) return Result<ICanHandleReplayForObserver.Error>.Success();

            var getReplayContext = await getContext(binding.Projection);
            if (!getReplayContext.TryGetResult(out var replayContext))
            {
                return await HandleMissingContext(key, binding.Pipeline, owner, onMissingContext);
            }

            if (owner is not null && !owner.Matches(replayContext.ReplayJobId)) return ICanHandleReplayForObserver.Error.CouldNotGetReplayContext;
            if (operation == ReplayOperation.Resume && observerDetails.ReplayJobId is Guid caller && replayContext.ReplayJobId is Guid job && caller != job)
            {
                return ICanHandleReplayForObserver.Error.CouldNotGetReplayContext;
            }

            var opening = operation is ReplayOperation.Begin or ReplayOperation.Resume;
            if (opening && owner is null)
            {
                // The sink can be partially open if admission fails. Keep the reservation but refuse delivery until admitted.
                owner = new(binding, observerDetails.ReplayJobId ?? replayContext.ReplayJobId);
                if (!_localReplays.Reserve(key, owner)) return ICanHandleReplayForObserver.Error.Failed;
            }

            if (owner is not null) await owner.StopDeliveries();
            var result = await doWork(binding.Pipeline, binding.Projection, replayContext);
            if (result.IsSuccess && owner is not null) CompleteReplayOperation(key, owner, opening);
            return result;
        }
        catch (Exception ex) when (ex is not GlobalProjectionReplayNotSupported)
        {
            logger.Failed(ex, key.ObserverId, observerDetails.Type);
            return ICanHandleReplayForObserver.Error.Failed;
        }
    }

    async Task<Result<ICanHandleReplayForObserver.Error>> HandleMissingContext(
        ObserverKey key, IProjectionPipeline pipeline, LocalProjectionReplays.Owner? owner, Func<IProjectionPipeline, Task>? close)
    {
        if (close is null) return ICanHandleReplayForObserver.Error.CouldNotGetReplayContext;

        if (owner is not null) await owner.StopDeliveries();
        await close(pipeline);
        if (owner is not null) _localReplays.Release(key, owner);
        return ICanHandleReplayForObserver.Error.CouldNotGetReplayContext;
    }

    void CompleteReplayOperation(ObserverKey key, LocalProjectionReplays.Owner owner, bool opening)
    {
        if (opening) owner.Open();
        else _localReplays.Release(key, owner);
    }

    enum ReplayOperation
    {
        Begin,
        Resume,
        Close,
        IgnoreLocal
    }
}
