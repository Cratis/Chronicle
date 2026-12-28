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

using SinkFailedPartition = Cratis.Chronicle.Storage.Sinks.FailedPartition;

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
    /// <inheritdoc/>
    public async Task<Result<ICanHandleReplayForObserver.Error>> BeginReplayFor(ObserverDetails observerDetails) => await DoWorkOnPipeline(
        observerDetails,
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

            await pipeline.ResumeReplay(context);
            var namespaceStorage = storage.GetEventStore(observerDetails.Key.EventStore).GetNamespace(observerDetails.Key.Namespace);
            return Result<ICanHandleReplayForObserver.Error>.Success();
        });

    /// <inheritdoc/>
    public async Task<Result<ICanHandleReplayForObserver.Error>> EndReplayFor(ObserverDetails observerDetails) => await DoWorkOnPipeline(
        observerDetails,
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
            await ProjectionBulkFailures.Record(grainFactory, observerDetails, failedPartitions, pipeline.ReturnFailures);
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

            if (!projectionPipelineManager.TryGetFor(observerDetails.Key.EventStore, observerDetails.Key.Namespace, observerDetails.Key.ObserverId, out var binding))
            {
                logger.ProjectionMissing(observerDetails.Key);
                return ICanHandleReplayForObserver.Error.Unknown;
            }

            if (binding.Projection.Scope == ProjectionScope.Global)
            {
                throw new GlobalProjectionReplayNotSupported();
            }

            var failedPartitions = (await binding.Pipeline.EndBulk()).ToArray();
            await ProjectionBulkFailures.Record(grainFactory, observerDetails, failedPartitions, binding.Pipeline.ReturnFailures);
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
        if (!CanHandle(observerDetails) || !projectionPipelineManager.TryGetFor(observerDetails.Key.EventStore, observerDetails.Key.Namespace, observerDetails.Key.ObserverId, out var binding))
        {
            return new(null, []);
        }

        var result = await binding.Pipeline.FlushBulk();
        await ProjectionBulkFailures.Record(grainFactory, observerDetails, result.FailedPartitions, binding.Pipeline.ReturnFailures);
        return result;
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<SinkFailedPartition>> EndBulkFor(ObserverDetails observerDetails, CancellationToken cancellationToken) =>
        (await DrainBulkFor(observerDetails, cancellationToken)).Failures;

    /// <inheritdoc/>
    public async Task<(IEnumerable<SinkFailedPartition> Failures, Action<IEnumerable<SinkFailedPartition>>? ReturnFailures)> DrainBulkFor(ObserverDetails observerDetails, CancellationToken cancellationToken)
    {
        if (!CanHandle(observerDetails) || !projectionPipelineManager.TryGetFor(observerDetails.Key.EventStore, observerDetails.Key.Namespace, observerDetails.Key.ObserverId, out var binding))
        {
            return ([], null);
        }

        return (await binding.Pipeline.EndBulk(cancellationToken), binding.Pipeline.ReturnFailures);
    }

    static bool CanHandle(ObserverDetails observerDetails) => observerDetails.Type == ObserverType.Projection;

    /// <summary>
    /// Leaves replay mode without writing anything the replay rebuilt to the read model's own container.
    /// </summary>
    /// <remarks>
    /// Leaving replay mode writes whatever is still held back to the read model's own container, which is wrong for an
    /// abandoned replay: that is partial state. Flushing it into the replay container first, while still in replay mode,
    /// leaves nothing to leak. Failed partitions of that flush are not recorded here: most describe the discarded container, and the
    /// observer can be waiting for the job that abandons. They are given back to the sink, which knows which of them were rejected in
    /// the read model's own container and reports those with the next live failures.
    /// </remarks>
    /// <param name="pipeline">The <see cref="IProjectionPipeline"/> to take out of replay mode.</param>
    /// <returns>Awaitable task.</returns>
    static async Task Abandon(IProjectionPipeline pipeline)
    {
        var failures = (await pipeline.EndBulk()).ToArray();
        try
        {
            await pipeline.LeaveReplay();
        }
        finally
        {
            pipeline.ReturnFailures(failures);
        }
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

    async Task<Result<ICanHandleReplayForObserver.Error>> DoWorkOnPipeline(
        ObserverDetails observerDetails,
        Func<IProjection, Task<Result<ReplayContext, GetContextError>>> getContext,
        Func<IProjectionPipeline, IProjection, ReplayContext, Task<Result<ICanHandleReplayForObserver.Error>>> doWork,
        Func<IProjectionPipeline, Task>? onMissingContext = null)
    {
        try
        {
            if (!CanHandle(observerDetails))
            {
                return ICanHandleReplayForObserver.Error.CannotHandle;
            }

            var binding = await ProjectionPipelineLookup.GetFor(projections, projectionPipelineManager, observerDetails.Key);
            if (binding is null)
            {
                logger.ProjectionMissing(observerDetails.Key);
                return ICanHandleReplayForObserver.Error.ProjectionNotFound;
            }

            var projection = binding.Projection;
            var pipeline = binding.Pipeline;
            if (projection.Scope == ProjectionScope.Global)
            {
                throw new GlobalProjectionReplayNotSupported();
            }

            var getReplayContext = await getContext(projection);
            if (!getReplayContext.TryGetResult(out var replayContext))
            {
                if (onMissingContext is not null)
                {
                    await onMissingContext(pipeline);
                }

                return ICanHandleReplayForObserver.Error.CouldNotGetReplayContext;
            }

            return await doWork(pipeline, projection, replayContext);
        }
        catch (Exception ex) when (ex is not GlobalProjectionReplayNotSupported)
        {
            logger.Failed(ex, observerDetails.Key.ObserverId, observerDetails.Type);
            return ICanHandleReplayForObserver.Error.Failed;
        }
    }
}
