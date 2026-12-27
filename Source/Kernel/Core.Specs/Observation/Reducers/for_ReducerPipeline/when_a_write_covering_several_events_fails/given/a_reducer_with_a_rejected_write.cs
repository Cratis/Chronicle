// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Net;
using System.Reflection;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Observation.Reducers.Clients;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.MongoDB;
using Cratis.Chronicle.Storage.MongoDB.Generations.Fencing;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Driver;
using MongoDB.Driver.Core.Clusters;
using MongoDB.Driver.Core.Connections;
using MongoDB.Driver.Core.Servers;
using SinkFailure = Cratis.Chronicle.Storage.Sinks.FailedPartition;

namespace Cratis.Chronicle.Observation.Reducers.for_ReducerPipeline.when_a_write_covering_several_events_fails.given;

public class a_reducer_with_a_rejected_write : for_Observer.given.an_observer
{
    const string Affected = "affected";
    const string Count = "count";
    protected static readonly Key _affected = new(Affected, ArrayIndexers.NoIndexers);
    static readonly EventStoreName _eventStore = "test-store";
    static readonly EventStoreNamespaceName _namespace = "test-namespace";
    static readonly RenderArgs<BsonDocument> _render = new(BsonDocumentSerializer.Instance, BsonSerializer.SerializerRegistry);
    protected readonly ReplayContext _replay = new(new("test-read-model", ReadModelGeneration.First), "test-model", "test-model-old", DateTimeOffset.UtcNow);
    protected Sink _sink;
    protected ReducerPipeline _pipeline;
    protected ISinkWrites _writes;
    protected bool _refuseImmediateWrite;
    readonly BsonDocument _stored = new() { { "_id", Affected }, { Count, 1 }, { WellKnownProperties.LastHandledEventSequenceNumber, 9L } };
    bool _rejectWrites = true;

    protected ulong RetryFrom { get; private set; }
    protected long WatermarkAfterFailure { get; private set; }
    protected long WatermarkAfterRetry => _stored[WellKnownProperties.LastHandledEventSequenceNumber].ToInt64();
    protected int CountAfterRetry => _stored[Count].ToInt32();

    void Establish()
    {
        var schema = JsonSchema.FromJson("""{"type":"object","properties":{"count":{"type":"integer"}}}""");
        var readModel = new ReadModelDefinition(
            "test-read-model",
            "test-model",
            "Test model",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Reducer,
            "test-observer",
            new(SinkConfigurationId.None, WellKnownSinkTypes.MongoDB),
            new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = schema },
            []);
        var collection = Substitute.For<IMongoCollection<BsonDocument>>();
        collection.CollectionNamespace.Returns(new CollectionNamespace("test", "test-model"));
        var indexes = Substitute.For<IMongoIndexManager<BsonDocument>>();
        collection.Indexes.Returns(indexes);
        indexes.ListAsync(Arg.Any<CancellationToken>()).Returns(_ => Cursor());
        collection.FindAsync(Arg.Any<FilterDefinition<BsonDocument>>(), Arg.Any<FindOptions<BsonDocument, BsonDocument>>(), Arg.Any<CancellationToken>())
            .Returns(call => IsAffected(call.ArgAt<FilterDefinition<BsonDocument>>(0)) ? Cursor(_stored.DeepClone().AsBsonDocument) : Cursor());
        var collections = Substitute.For<ISinkCollections>();
        collections.GetCollection().Returns(collection);

        _writes = Substitute.For<ISinkWrites>();
        _writes.InBatch(Arg.Any<Func<Task<SinkWriteResult>>>()).Returns(call => call.Arg<Func<Task<SinkWriteResult>>>()());
        _writes.BulkWrite(collection, Arg.Any<IReadOnlyList<WriteModel<BsonDocument>>>(), Arg.Any<IReadOnlySet<WriteModel<BsonDocument>>?>(), Arg.Any<CancellationToken>())
            .Returns(call => ExecuteBulk(call.ArgAt<IReadOnlyList<WriteModel<BsonDocument>>>(1)));
        _writes.UpdateOne(collection, Arg.Any<FilterDefinition<BsonDocument>>(), Arg.Any<UpdateDefinition<BsonDocument>>(), Arg.Any<UpdateOptions>())
            .Returns(call =>
            {
                if (_refuseImmediateWrite)
                {
                    var connection = new ConnectionId(new ServerId(new ClusterId(), new DnsEndPoint("localhost", 27017)));
                    var error = (WriteError)Activator.CreateInstance(
                        typeof(WriteError),
                        BindingFlags.Instance | BindingFlags.NonPublic,
                        null,
                        [ServerErrorCategory.Uncategorized, 121, "Document validation failed", new BsonDocument()],
                        null)!;
                    throw new MongoWriteException(connection, error, null, null);
                }

                Store(call.ArgAt<UpdateDefinition<BsonDocument>>(2));
                return new UpdateResult.Acknowledged(1, 1, null);
            });

        var formats = new TypeFormats();
        var expando = new ExpandoObjectConverter(formats);
        var converter = new MongoDBConverter(expando, formats, readModel, NullLogger<MongoDBConverter>.Instance);
        _sink = new Sink(
            readModel,
            converter,
            collections,
            new ChangesetConverter(readModel, converter, collections, expando),
            expando,
            Substitute.For<IReadModelChangeStreams>(),
            NullLogger<Sink>.Instance,
            _writes);

        var compliance = Substitute.For<IReadModelsCompliance>();
        compliance.Apply(_eventStore, _namespace, Arg.Any<JsonSchema>(), Arg.Any<string>(), Arg.Any<ExpandoObject>())
            .Returns(call => call.Arg<ExpandoObject>());
        compliance.Release(_eventStore, _namespace, Arg.Any<JsonSchema>(), Arg.Any<ExpandoObject>())
            .Returns(call => call.Arg<ExpandoObject>());
        _pipeline = new ReducerPipeline(readModel, _sink, new ObjectComparer(), compliance, _eventStore, _namespace, () => Task.CompletedTask, true);
    }

    protected async Task Retry(IEnumerable<SinkFailure> failures)
    {
        await _observer.PartitionsFailed(failures.ToArray());
        RetryFrom = _failedPartitionsState.Partitions.Single(partition => partition.Partition == _affected).EffectiveRetryStart.Value;
        WatermarkAfterFailure = _stored[WellKnownProperties.LastHandledEventSequenceNumber].ToInt64();

        _rejectWrites = false;
        await _pipeline.Reduce(Context(_affected, RetryFrom, 3), Fold, createNotification: false);
        await _sink.EndBulk();
    }

    protected static ReducerContext Context(Key key, ulong first, int count) =>
        new([.. Enumerable.Range(0, count).Select(index => EventFor(key, first + (ulong)index))], key);

    protected static AppendedEvent EventFor(Key key, ulong sequenceNumber)
    {
        var context = EventContext.From(
            _eventStore,
            _namespace,
            EventType.Unknown,
            EventSourceType.Default,
            (string)key.Value,
            EventStreamType.All,
            EventStreamId.Default,
            sequenceNumber,
            CorrelationId.NotSet);
        return new AppendedEvent(context, new ExpandoObject());
    }

    protected static Task<ReducerSubscriberResult> Fold(IEnumerable<AppendedEvent> events, ExpandoObject? previous)
    {
        var count = previous is not null && ((IDictionary<string, object?>)previous).TryGetValue(Count, out var value)
            ? Convert.ToInt32(value)
            : 0;
        var state = new ExpandoObject();
        ((IDictionary<string, object?>)state)[Count] = count + events.Count();
        return Task.FromResult(new ReducerSubscriberResult(new(ObserverSubscriberState.Ok, events.Last().Context.SequenceNumber, [], string.Empty), state));
    }

    protected static async Task<IReadOnlyDictionary<Key, ReducerSubscriberResult>> FoldPage(IReadOnlyList<ReducerPagePartition> partitions)
    {
        var results = new Dictionary<Key, ReducerSubscriberResult>();
        foreach (var partition in partitions)
        {
            results.Add(partition.Key, await Fold(partition.Events, partition.InitialState));
        }

        return results;
    }

    static bool IsAffected(FilterDefinition<BsonDocument> filter) => filter.Render(_render).ToJson().Contains(Affected, StringComparison.Ordinal);

    static IAsyncCursor<BsonDocument> Cursor(params BsonDocument[] documents)
    {
        var cursor = Substitute.For<IAsyncCursor<BsonDocument>>();
        cursor.Current.Returns(documents);
        cursor.MoveNext(Arg.Any<CancellationToken>()).Returns(true, false);
        cursor.MoveNextAsync(Arg.Any<CancellationToken>()).Returns(true, false);
        return cursor;
    }

    Task ExecuteBulk(IReadOnlyList<WriteModel<BsonDocument>> requests)
    {
        for (var index = 0; index < requests.Count; index++)
        {
            if (requests[index] is not UpdateOneModel<BsonDocument> write || !IsAffected(write.Filter)) continue;
            if (_rejectWrites)
            {
                var connection = new ConnectionId(new ServerId(new ClusterId(), new DnsEndPoint("localhost", 27017)));
                var error = (BulkWriteError)Activator.CreateInstance(
                    typeof(BulkWriteError),
                    BindingFlags.Instance | BindingFlags.NonPublic,
                    null,
                    [index, ServerErrorCategory.DuplicateKey, 11000, "Rejected update", new BsonDocument()],
                    null)!;
                var result = new BulkWriteResult<BsonDocument>.Acknowledged(requests.Count, 0, 0, 0, 0, requests.Take(index + 1).ToArray(), []);
                throw new MongoBulkWriteException<BsonDocument>(connection, result, [error], null, requests.Skip(index + 1));
            }

            Store(write.Update);
        }

        return Task.CompletedTask;
    }

    void Store(UpdateDefinition<BsonDocument> update)
    {
        var document = update.Render(_render);
        foreach (var value in document["$set"].AsBsonDocument)
        {
            _stored[value.Name] = value.Value;
        }

        const string watermark = WellKnownProperties.LastHandledEventSequenceNumber;
        var next = document["$max"][watermark].ToInt64();
        _stored[watermark] = Math.Max(_stored[watermark].ToInt64(), next);
    }
}
