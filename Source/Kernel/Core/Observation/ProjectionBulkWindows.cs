// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Projections.Engine.Pipelines;
using Cratis.Chronicle.Storage.Sinks;

using SinkFailedPartition = Cratis.Chronicle.Storage.Sinks.FailedPartition;

namespace Cratis.Chronicle.Observation;

/// <summary>Settles the replay and ordinary projection writes without hiding either bulk window.</summary>
internal static class ProjectionBulkWindows
{
    /// <summary>Finds each distinct pipeline whose bulk writes need settling.</summary>
    /// <param name="manager">The pipeline registry.</param>
    /// <param name="key">The observer whose windows are being settled.</param>
    /// <param name="owner">The locally admitted replay, if any.</param>
    /// <returns>The owning, draining and current pipelines that participate.</returns>
    internal static IEnumerable<IProjectionPipeline> For(IProjectionPipelineManager manager, ObserverKey key, LocalProjectionReplays.Owner? owner)
    {
        var hasSession = manager.TryGetFor(key.EventStore, key.Namespace, key.ObserverId, out var session);
        if (owner is not null) yield return owner.Binding.Pipeline;
        if (hasSession && session is not null && !ReferenceEquals(session.Pipeline, owner?.Binding.Pipeline)) yield return session.Pipeline;

        if (owner is not null && manager.TryGetCurrent(key.EventStore, key.Namespace, key.ObserverId, out var current) &&
            !ReferenceEquals(current.Pipeline, owner.Binding.Pipeline) && !ReferenceEquals(current.Pipeline, session?.Pipeline))
        {
            yield return current.Pipeline;
        }
    }

    /// <summary>Flushes each window and records failures from every flush that returned.</summary>
    /// <param name="pipelines">The pipelines to flush.</param>
    /// <param name="grainFactory">The grain factory used to record failures.</param>
    /// <param name="observer">The observer that owns the failed partitions.</param>
    /// <returns>The individual flush results.</returns>
    internal static async Task<BulkFlushResult[]> Flush(IEnumerable<IProjectionPipeline> pipelines, IGrainFactory grainFactory, ObserverDetails observer)
    {
        var flushes = pipelines.Select(async pipeline => await pipeline.FlushBulk()).ToArray();
        try
        {
            return await Task.WhenAll(flushes);
        }
        finally
        {
            // A failed flush prevents confirmation, but must not erase the failed positions returned by another binding.
            var failures = flushes.Where(flush => flush.IsCompletedSuccessfully).SelectMany(flush => flush.Result.FailedPartitions);
            await ProjectionBulkFailures.Record(grainFactory, observer, failures);
        }
    }

    /// <summary>Combines failures for callers that can carry only one window token.</summary>
    /// <param name="results">The individual flush results.</param>
    /// <returns>The first window's token and all failed partitions.</returns>
    internal static BulkFlushResult SingleResult(BulkFlushResult[] results) =>
        new(results.FirstOrDefault()?.WindowId, results.SelectMany(result => result.FailedPartitions).ToArray());

    /// <summary>Ends every participating bulk window.</summary>
    /// <param name="pipelines">The pipelines to settle.</param>
    /// <param name="cancellationToken">The token for cancelling settlement.</param>
    /// <returns>The failed partitions across the windows.</returns>
    internal static async Task<IEnumerable<SinkFailedPartition>> End(IEnumerable<IProjectionPipeline> pipelines, CancellationToken cancellationToken)
    {
        var results = await Task.WhenAll(pipelines.Select(async pipeline => await pipeline.EndBulk(cancellationToken)));
        return results.SelectMany(failures => failures).ToArray();
    }
}
