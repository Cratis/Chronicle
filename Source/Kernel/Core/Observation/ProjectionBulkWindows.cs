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

    internal static BulkFlushResult SingleResult(BulkFlushResult[] results) =>
        new(results.FirstOrDefault()?.WindowId, results.SelectMany(result => result.FailedPartitions).ToArray());

    internal static async Task<IEnumerable<SinkFailedPartition>> End(IEnumerable<IProjectionPipeline> pipelines, CancellationToken cancellationToken)
    {
        var results = await Task.WhenAll(pipelines.Select(async pipeline => await pipeline.EndBulk(cancellationToken)));
        return results.SelectMany(failures => failures).ToArray();
    }
}
