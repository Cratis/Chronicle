// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Observation;

/// <summary>
/// Extension methods for aggregation related to <see cref="ObserverState"/>.
/// </summary>
public static class ObserverStateAggregateExtensions
{
    /// <summary>
    /// Join with the count of failed partitions for the observer, without embedding the partitions themselves.
    /// </summary>
    /// <param name="aggregation">The aggregation to join.</param>
    /// <param name="failedPartitions">The collection of <see cref="FailedPartition"/> to count against.</param>
    /// <returns>New aggregation now based on <see cref="ObserverStateWithFailedPartitionCount"/>.</returns>
    /// <remarks>
    /// Counts server-side through a <c language="csharp">$count</c> sub-pipeline rather than a plain equality <c language="csharp">$lookup</c>, so the
    /// pipeline never has to materialize every matching <see cref="FailedPartition"/> document into one output
    /// document. An observer whose failed partitions total more than MongoDB's 16 MB document limit can still be
    /// read; only the count, which is all a caller of <see cref="ObserverStateStorage.Get"/> or
    /// <see cref="ObserverStateStorage.GetAll"/> ever used from the joined list, crosses the pipeline stage.
    /// </remarks>
    public static IAggregateFluent<ObserverStateWithFailedPartitionCount> JoinWithFailedPartitionCount(
        this IAggregateFluent<ObserverState> aggregation,
        IMongoCollection<FailedPartition> failedPartitions)
    {
        var registry = BsonSerializer.SerializerRegistry;
        var localField = new ExpressionFieldDefinition<ObserverState, ObserverId>(_ => _.Id)
            .Render(new RenderArgs<ObserverState>(registry.GetSerializer<ObserverState>(), registry));
        var foreignField = new ExpressionFieldDefinition<FailedPartition, ObserverId>(_ => _.ObserverId)
            .Render(new RenderArgs<FailedPartition>(registry.GetSerializer<FailedPartition>(), registry));

        var countPipeline = new EmptyPipelineDefinition<FailedPartition>()
            .Match(new BsonDocument("$expr", new BsonDocument("$eq", new BsonArray { $"${foreignField.FieldName}", "$$observerId" })))
            .Count();

        return aggregation.Lookup<ObserverState, FailedPartition, AggregateCountResult, IEnumerable<AggregateCountResult>, ObserverStateWithFailedPartitionCount>(
            failedPartitions,
            new BsonDocument("observerId", $"${localField.FieldName}"),
            countPipeline,
            result => result.FailedPartitionCountResult,
            null);
    }
}
