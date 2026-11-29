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
    const string FailedPartitionCountLookupField = "_failedPartitionCountLookup";

    /// <summary>
    /// Join with the count of failed partitions for the observer, without embedding the partitions themselves.
    /// </summary>
    /// <param name="aggregation">The aggregation to join.</param>
    /// <param name="failedPartitions">The collection of <see cref="FailedPartition"/> to count against.</param>
    /// <returns>New aggregation, still based on <see cref="ObserverState"/>.</returns>
    /// <remarks>
    /// Counts server-side through a <c language="csharp">$count</c> sub-pipeline rather than a plain equality <c language="csharp">$lookup</c>, so the
    /// pipeline never has to materialize every matching <see cref="FailedPartition"/> document into one output
    /// document. An observer whose failed partitions total more than MongoDB's 16 MB document limit can still be
    /// read; only the count, which is all a caller of <see cref="ObserverStateStorage.Get"/> or
    /// <see cref="ObserverStateStorage.GetAll"/> ever used from the joined list, crosses the pipeline stage. The
    /// live count overwrites <see cref="ObserverState.FailedPartitionCount"/> directly, so the output document
    /// keeps the plain <see cref="ObserverState"/> shape.
    /// </remarks>
    public static IAggregateFluent<ObserverState> JoinWithFailedPartitionCount(
        this IAggregateFluent<ObserverState> aggregation,
        IMongoCollection<FailedPartition> failedPartitions)
    {
        var registry = BsonSerializer.SerializerRegistry;
        var localField = new ExpressionFieldDefinition<ObserverState, ObserverId>(_ => _.Id)
            .Render(new RenderArgs<ObserverState>(registry.GetSerializer<ObserverState>(), registry));
        var foreignField = new ExpressionFieldDefinition<FailedPartition, ObserverId>(_ => _.ObserverId)
            .Render(new RenderArgs<FailedPartition>(registry.GetSerializer<FailedPartition>(), registry));
        var countField = new ExpressionFieldDefinition<ObserverState, int>(_ => _.FailedPartitionCount)
            .Render(new RenderArgs<ObserverState>(registry.GetSerializer<ObserverState>(), registry));

        var lookupStage = new BsonDocument("$lookup", new BsonDocument
        {
            { "from", failedPartitions.CollectionNamespace.CollectionName },
            { "let", new BsonDocument("observerId", $"${localField.FieldName}") },
            {
                "pipeline", new BsonArray
                {
                    new BsonDocument("$match", new BsonDocument("$expr", new BsonDocument("$eq", new BsonArray { $"${foreignField.FieldName}", "$$observerId" }))),
                    new BsonDocument("$count", "count")
                }
            },
            { "as", FailedPartitionCountLookupField }
        });

        var addFieldsStage = new BsonDocument("$addFields", new BsonDocument(
            countField.FieldName,
            new BsonDocument("$ifNull", new BsonArray
            {
                new BsonDocument("$first", $"${FailedPartitionCountLookupField}.count"),
                0
            })));

        var unsetStage = new BsonDocument("$unset", FailedPartitionCountLookupField);

        return aggregation
            .AppendStage<BsonDocument>(lookupStage)
            .AppendStage<BsonDocument>(addFieldsStage)
            .AppendStage<ObserverState>(unsetStage);
    }
}
