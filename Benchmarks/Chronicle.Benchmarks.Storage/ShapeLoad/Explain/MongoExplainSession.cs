// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad.Explain;

/// <summary>Plan and storage statistics for one MongoDB fixture collection.</summary>
/// <param name="collection">The fixture collection.</param>
/// <param name="target">Its kernel storage target.</param>
/// <param name="capture">The driver command observer.</param>
internal sealed class MongoExplainSession(IMongoCollection<BsonDocument> collection, ShapeTarget target, MongoShapeCapture capture) : IShapeExplainSession
{
    readonly string _name = collection.CollectionNamespace.CollectionName;

    /// <inheritdoc/>
    public Task Prepare() => Task.CompletedTask;

    /// <inheritdoc/>
    public async Task<CapturedShape?> Capture(ShapeQuery query, ShapeSample sample) => await capture.Observe(
        collection.Database.DatabaseNamespace.DatabaseName,
        _name,
        () => query.Issue(target.Storage, sample).WaitAsync(RunBudget.Current.Token));

    /// <inheritdoc/>
    public async Task<PlanEvidence> Explain(CapturedShape query, string rawPlanPath, IIndexToggle? toggle = null)
    {
        var explain = new BsonDocument { ["explain"] = ((MongoShape)query).Command, ["verbosity"] = "executionStats" };
        var plan = await collection.Database.RunCommandAsync<BsonDocument>(explain, cancellationToken: RunBudget.Current.Token);
        await File.WriteAllTextAsync(rawPlanPath, plan.ToJson(), RunBudget.Current.Token);
        return PlanParsers.Mongo(plan) with { RawPlanPath = Path.GetFileName(rawPlanPath) };
    }

    /// <inheritdoc/>
    public async Task<IndexSnapshot> Indexes()
    {
        using var cursor = await collection.Indexes.ListAsync(RunBudget.Current.Token);
        var indexes = await cursor.ToListAsync(RunBudget.Current.Token);
        return new([.. indexes.Select(index => new IndexDefinition(_name, index["name"].AsString, index.ToJson(), index.GetValue("hidden", false).ToBoolean(), index["name"] == "_id_")).OrderBy(index => index.Name, StringComparer.Ordinal)]);
    }

    /// <inheritdoc/>
    public async Task<IndexStats> Usage()
    {
        // The client belongs to the benchmark container. Flush without taking a write lock.
        var admin = collection.Database.Client.GetDatabase("admin");
        await admin.RunCommandAsync<BsonDocument>(new BsonDocument("fsync", 1), cancellationToken: RunBudget.Current.Token);
        var stats = (await Aggregate(new("$collStats", new BsonDocument("storageStats", new BsonDocument())))).Single()["storageStats"].AsBsonDocument;
        var indexes = await Aggregate(new("$indexStats", new BsonDocument()));
        var usage = indexes.ToDictionary(row => row["name"].AsString, Counters, StringComparer.Ordinal);
        return new(
            stats["indexSizes"].AsBsonDocument.Elements.ToDictionary(field => field.Name, field => field.Value.ToInt64(), StringComparer.Ordinal),
            usage,
            [new(_name, stats["size"].ToInt64(), stats["storageSize"].ToInt64(), stats["totalSize"].ToInt64())],
            "Mongo size is logical; storageSize is physical compressed data measured after fsync; totalSize includes indexes. Explain can bypass usage counters; hide/unhide resets the affected index's counter.",
            stats["totalIndexSize"].ToInt64());
    }

    /// <inheritdoc/>
    public IIndexToggle Toggle(IndexVariant variant, CandidateIndex[] indexes) => new MongoIndexToggle(collection, variant, indexes.Single());

    static IReadOnlyDictionary<string, long> Counters(BsonDocument row) => new Dictionary<string, long>(StringComparer.Ordinal)
    {
        ["ops"] = row["accesses"]["ops"].ToInt64()
    };

    async Task<List<BsonDocument>> Aggregate(BsonDocument stage)
    {
        PipelineDefinition<BsonDocument, BsonDocument> pipeline = new[] { stage };
        using var cursor = await collection.AggregateAsync(pipeline, cancellationToken: RunBudget.Current.Token);
        return await cursor.ToListAsync(RunBudget.Current.Token);
    }
}
