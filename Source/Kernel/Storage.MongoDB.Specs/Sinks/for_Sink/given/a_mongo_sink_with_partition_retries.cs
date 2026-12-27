// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.given;

/// <summary>
/// A real MongoDB sink whose caller records delivery results and retries failed partitions outside the bulk window.
/// </summary>
/// <param name="fixture">The MongoDB server to run against.</param>
public class a_mongo_sink_with_partition_retries(MongoDBFixture fixture) : Specification
{
    const int DocumentValidationFailure = 121;

    readonly MongoSinkHarness _harness = new() { Fixture = fixture };
    readonly List<Delivery> _deliveredEvents = [];
    readonly List<FailedPartition> _reportedFailures = [];
    IMongoCollection<BsonDocument> _collection = default!;

    protected ISink Sink { get; private set; } = default!;
    protected string[] RetryFailures { get; private set; } = [];
    protected string[] ReportedPositions => _reportedFailures
        .Select(failure => $"{failure.EventSourceId}:{failure.EventSequenceNumber.Value}")
        .Order(StringComparer.Ordinal)
        .ToArray();

    void Destroy() => _harness.Dispose();

    protected async Task<ReadModelDefinition> CreateSink(ReadModelObserverType observerType, string schema)
    {
        var readModel = new ReadModelDefinition(
            "counted_roots",
            "counted_roots",
            "Counted roots",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            observerType,
            ReadModelObserverIdentifier.Unspecified,
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = await JsonSchema.FromJsonAsync(schema) },
            []);
        Sink = _harness.CreateSink(readModel);
        _collection = new SinkCollections(readModel, _harness.Database).GetCollection();
        return readModel;
    }

    protected Task ValidateWith(BsonDocument validator) => _harness.Database.RunCommandAsync<BsonDocument>(new BsonDocument
    {
        ["collMod"] = _collection.CollectionNamespace.CollectionName,
        ["validator"] = validator
    });

    protected Task<BsonDocument> Document(string key) => _collection.Find(Builders<BsonDocument>.Filter.Eq("_id", key)).SingleAsync();

    protected async Task Deliver(AppendedEvent @event, Func<AppendedEvent, Task<IEnumerable<FailedPartition>>> handle)
    {
        _deliveredEvents.Add(new(@event, handle));
        Record(await handle(@event));
    }

    protected void Record(IEnumerable<FailedPartition> failures) => _reportedFailures.AddRange(failures);

    protected Task DrainWith(AppendedEvent @event, Key key) => Deliver(@event, async trigger =>
    {
        var changeset = new Changeset<AppendedEvent, ExpandoObject>(new ObjectComparer(), trigger, new ExpandoObject());
        changeset.SetProperties([PropertyMappers.FromEventValueProvider("total", _ => 1)], ArrayIndexers.NoIndexers);
        return await Sink.ApplyChangesImmediately(key, changeset, trigger.Context.SequenceNumber, SinkWriteMode.Always);
    });

    protected async Task RetryReportedPartitions()
    {
        var retryFailures = new List<string>();
        foreach (var partition in _reportedFailures.GroupBy(failure => failure.EventSourceId))
        {
            var start = partition.Min(failure => failure.EventSequenceNumber.Value);
            var events = _deliveredEvents.Where(delivery =>
                (Key)delivery.Event.Context.EventSourceId == partition.Key && delivery.Event.Context.SequenceNumber.Value >= start);
            foreach (var delivery in events.OrderBy(delivery => delivery.Event.Context.SequenceNumber.Value))
            {
                try
                {
                    var failures = (await delivery.Handle(delivery.Event)).ToArray();
                    retryFailures.AddRange(failures.Select(failure => failure.EventSourceId.ToString()));
                    if (failures.Any(failure => failure.EventSourceId == partition.Key)) break;
                }
                catch (MongoWriteException exception) when (exception is { WriteError.Code: DocumentValidationFailure, WriteConcernError: null })
                {
                    // Outside bulk, a validation error can be thrown rather than returned as a failed partition.
                    retryFailures.Add(partition.Key.ToString());
                    break;
                }
            }
        }

        RetryFailures = [.. retryFailures];
    }

    sealed record Delivery(AppendedEvent Event, Func<AppendedEvent, Task<IEnumerable<FailedPartition>>> Handle);
}
