// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Monads;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_looking_up_a_parent_across_roots.given;

public abstract class a_real_collection_of_roots_with_children(MongoDBFixture fixture) : Indexing.given.a_real_namespace_database(fixture)
{
    protected const string CollectionName = "roots";
    protected const string ChildPath = "items.id";
    protected const string QueriedPath = "items._id";
    protected const int RootCount = 2000;
    protected const int DocumentCount = RootCount + 3;
    const string AbsentParent = "absent-parent";
    const string LegacyParent = "legacy-parent";
    const string SharedParent = "shared-parent";

    protected IMongoCollection<BsonDocument> _collection;
    protected Sink _sink;
    JsonSchema _schema;

    async Task Establish()
    {
        await _rawDatabase.RunCommandAsync<BsonDocument>(new BsonDocument("profile", 2));
        _collection = _rawDatabase.GetCollection<BsonDocument>(CollectionName);
        var documents = Enumerable.Range(0, RootCount).Select(i => Root($"root-{i}", new BsonDocument
        {
            { "_id", new BsonDocument { { "a", $"x-{i}" }, { "b", $"y-{i}" } } },
            { "name", $"item-{i}" }
        }));
        await _collection.InsertManyAsync(documents.Concat([
            Root("root-legacy", new BsonDocument("_id", LegacyParent)),
            Root("root-shared-1", new BsonDocument("_id", SharedParent)),
            Root("root-shared-2", new BsonDocument("_id", SharedParent))
        ]));

        _schema = await JsonSchema.FromJsonAsync("""
            {
              "type": "object",
              "properties": {
                "id": { "type": "string" },
                "items": {
                  "type": "array",
                  "items": {
                    "type": "object",
                    "properties": {
                      "id": {
                        "type": "object",
                        "properties": {
                          "a": { "type": "string" },
                          "b": { "type": "string" }
                        }
                      },
                      "name": { "type": "string" }
                    }
                  }
                }
              }
            }
            """);
        _sink = CreateSink();
    }

    protected Sink CreateSink(params IndexDefinition[] indexes)
    {
        var collections = Substitute.For<ISinkCollections>();
        collections.GetCollection().Returns(_collection);
        var converter = Substitute.For<IMongoDBConverter>();
        converter.ToBsonValue(Arg.Any<Key>()).Returns(call => new BsonString(call.Arg<Key>().Value.ToString()));
        var readModel = new ReadModelDefinition(
            CollectionName,
            CollectionName,
            "Roots with children",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            ReadModelObserverIdentifier.Unspecified,
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema> { { ReadModelGeneration.First, _schema } },
            indexes);
        var typeFormats = new TypeFormats();
        var realConverter = new MongoDBConverter(new ExpandoObjectConverter(typeFormats), typeFormats, readModel, NullLogger<MongoDBConverter>.Instance);
        converter.ToStoredChildIdentifier(Arg.Any<object>(), Arg.Any<PropertyPath>())
            .Returns(call => realConverter.ToStoredChildIdentifier(call.ArgAt<object>(0), call.ArgAt<PropertyPath>(1)));
        return new Sink(
            readModel,
            converter,
            collections,
            Substitute.For<IChangesetConverter>(),
            Substitute.For<IExpandoObjectConverter>(),
            Substitute.For<IReadModelChangeStreams>());
    }

    protected async Task<IndexMeasurement> MeasureIndex(string name, TimeSpan buildTime)
    {
        var index = await IndexFor(CollectionName, name);
        var command = new BsonDocument
        {
            { "aggregate", CollectionName },
            { "pipeline", new BsonArray { new BsonDocument("$collStats", new BsonDocument("storageStats", new BsonDocument())) } },
            { "cursor", new BsonDocument() }
        };
        var stats = await _rawDatabase.RunCommandAsync<BsonDocument>(command);
        return new IndexMeasurement(name, index["key"].AsBsonDocument, buildTime, stats["cursor"]["firstBatch"][0]["storageStats"]["indexSizes"][name].ToInt64());
    }

    protected async Task<LookupMeasurements> MeasureLookups()
    {
        var miss = await Measure(AbsentParent, await Lookup(AbsentParent));
        var legacy = await Measure(LegacyParent, await Lookup(LegacyParent));
        var shared = await Measure(SharedParent, await Lookup(SharedParent));
        var scoped = await _sink.TryFindRootKeyByChildValueInRoot(ChildPath, AbsentParent, new Key("root-1", ArrayIndexers.NoIndexers));
        return new LookupMeasurements(miss, legacy, shared, await Measure("scoped miss", scoped));
    }

    protected void WriteMeasurements(LookupMeasurements measurements, IndexMeasurement? index = null)
    {
        var output = TestContext.Current.TestOutputHelper;
        output?.WriteLine($"{measurements.Miss}\n{measurements.Legacy}\n{measurements.Shared}\n{measurements.Scoped}");
        if (index is not null)
        {
            output?.WriteLine(index.ToString());
        }
    }

    protected async Task<LookupMeasurement> Measure(string lookup, Option<Key> result)
    {
        var (stage, returned, keys, documents, profiler) = await LastQueryStats();
        var outcome = result.TryGetValue(out var key) ? key.Value?.ToString() : null;
        var measurement = new LookupMeasurement(lookup, outcome, stage, returned, keys, documents, profiler);
        TestContext.Current.SendDiagnosticMessage(measurement.ToString());
        return measurement;
    }

    static BsonDocument Root(string id, BsonDocument item) => new()
    {
        { "_id", id },
        { "items", new BsonArray { item } }
    };

    static string? FindAccessStage(BsonDocument plan)
    {
        if (plan.TryGetValue("stage", out var stage) &&
            (string.Equals(stage.AsString, "IXSCAN", StringComparison.Ordinal) ||
             string.Equals(stage.AsString, "COLLSCAN", StringComparison.Ordinal) ||
             string.Equals(stage.AsString, "IDHACK", StringComparison.Ordinal)))
        {
            return stage.AsString;
        }
        foreach (var child in plan.Elements.Select(element => element.Value))
        {
            if (child.IsBsonDocument && FindAccessStage(child.AsBsonDocument) is { } found)
            {
                return found;
            }
            if (child.IsBsonArray)
            {
                var branch = child.AsBsonArray.Where(value => value.IsBsonDocument)
                    .Select(value => FindAccessStage(value.AsBsonDocument)).FirstOrDefault(value => value is not null);
                if (branch is not null)
                {
                    return branch;
                }
            }
        }
        return null;
    }

    Task<Option<Key>> Lookup(string value) => _sink.TryFindRootKeyByChildValue(ChildPath, value);

    async Task<(string Stage, int Returned, int Keys, int Documents, ProfilerStats Profiler)> LastQueryStats()
    {
        var filter = new BsonDocument { { "ns", _collection.CollectionNamespace.FullName }, { "op", "query" } };
        var entry = await _rawDatabase.GetCollection<BsonDocument>("system.profile").Find(filter)
            .Sort(new BsonDocument("$natural", -1)).FirstAsync();
        var profiler = new ProfilerStats(entry["planSummary"].AsString, entry["nreturned"].ToInt32(), entry["keysExamined"].ToInt32(), entry["docsExamined"].ToInt32());
        var command = entry["command"].AsBsonDocument;
        foreach (var field in new[] { "$db", "lsid", "$clusterTime", "$readPreference" })
        {
            command.Remove(field);
        }
        var explain = await _rawDatabase.RunCommandAsync<BsonDocument>(new BsonDocument { { "explain", command }, { "verbosity", "executionStats" } });
        var winningPlan = explain["queryPlanner"]["winningPlan"].AsBsonDocument;
        var plan = winningPlan.GetValue("queryPlan", winningPlan).AsBsonDocument;
        var stats = explain["executionStats"];
        return (FindAccessStage(plan) ?? plan["stage"].AsString, stats["nReturned"].ToInt32(), stats["totalKeysExamined"].ToInt32(), stats["totalDocsExamined"].ToInt32(), profiler);
    }

    protected record LookupMeasurements(LookupMeasurement Miss, LookupMeasurement Legacy, LookupMeasurement Shared, LookupMeasurement Scoped);

    protected record LookupMeasurement(string Lookup, string? Root, string Stage, int Returned, int Keys, int Documents, ProfilerStats Profiler);

    protected record ProfilerStats(string PlanSummary, int Returned, int Keys, int Documents);

    protected record IndexMeasurement(string Name, BsonDocument Key, TimeSpan BuildTime, long SizeBytes);
}
