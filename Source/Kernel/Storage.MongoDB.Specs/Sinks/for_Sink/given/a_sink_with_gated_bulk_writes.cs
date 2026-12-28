// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.MongoDB.Sinks.given;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.given;

/// <summary>
/// A sink over a substituted collection whose first bulk write is held until the spec releases it, so a spec can act
/// while the flush is in flight. Every operation the sink sends - in a bulk batch or directly - is recorded in order.
/// </summary>
public class a_sink_with_gated_bulk_writes : Specification
{
    protected Sink _sink;
    protected RecordingLogger _logger = new();
    protected IMongoCollection<BsonDocument> _collection;
    protected SinkCollections _collections;
    protected IMongoCollection<BsonDocument> _replayCollection;
    protected readonly TaskCompletionSource _firstFlushStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    protected readonly TaskCompletionSource _releaseFirstFlush = new(TaskCreationOptions.RunContinuationsAsynchronously);
    protected readonly TaskCompletionSource _conversionStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    protected readonly TaskCompletionSource _releaseConversion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    protected readonly List<WriteModel<BsonDocument>[]> _batches = [];
    protected readonly List<UpdateOneModel<BsonDocument>> _directWrites = [];
    protected readonly List<UpdateOneModel<BsonDocument>> _written = [];
    protected readonly Key _firstKey = new("first", ArrayIndexers.NoIndexers);
    protected readonly Key _secondKey = new("second", ArrayIndexers.NoIndexers);
    protected readonly Exception _unexpectedFailure = new BulkServerUnavailable();
    protected bool _holdFirstFlush = true;
    protected bool _throwFirstBatch;
    protected bool _rejectNextBatch;
    protected bool _holdNextConversion;

    private protected virtual BulkStateCacheMetrics? BulkCacheMetrics => null;

    protected virtual TimeSpan WindowWaitTimeout => TimeSpan.FromSeconds(20);

    protected virtual TimeSpan FailureReturnTimeout => TimeSpan.FromMinutes(5);

    protected virtual bool UseSeparateReplayCollection => false;

    void Establish()
    {
        var readModel = new ReadModelDefinition(
            "bulk-model",
            "BulkModel",
            "bulk",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            ReadModelObserverIdentifier.Unspecified,
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema> { { ReadModelGeneration.First, JsonSchema.FromType<Model>() } },
            []);
        var formats = new TypeFormats();
        var expando = new ExpandoObjectConverter(formats);
        var converter = new MongoDBConverter(expando, formats, readModel, NullLogger<MongoDBConverter>.Instance);
        _collection = Substitute.For<IMongoCollection<BsonDocument>>();
        _collection.CollectionNamespace.Returns(new CollectionNamespace(new DatabaseNamespace("specs"), "bulk"));
        var collections = UseSeparateReplayCollection ? CreateRoutedCollections(readModel) : CreateFixedCollections(readModel);
        _sink = new Sink(
            readModel,
            converter,
            collections,
            new GatedConverter(this, new ChangesetConverter(readModel, converter, collections, expando)),
            expando,
            new ReadModelChangeStreams(NullLogger<ReadModelChangeStreams>.Instance),
            _logger)
        {
            BulkCacheMetrics = BulkCacheMetrics,
            BulkWindowWaitTimeout = WindowWaitTimeout,
            FailureReturnTimeout = FailureReturnTimeout
        };
        _collection.BulkWriteAsync(Arg.Any<IEnumerable<WriteModel<BsonDocument>>>(), Arg.Any<BulkWriteOptions>(), Arg.Any<CancellationToken>())
            .Returns(info => WriteBatch(info.ArgAt<IEnumerable<WriteModel<BsonDocument>>>(0).ToArray()));
        _collection.UpdateOneAsync(Arg.Any<FilterDefinition<BsonDocument>>(), Arg.Any<UpdateDefinition<BsonDocument>>(), Arg.Any<UpdateOptions>(), Arg.Any<CancellationToken>())
            .Returns(info =>
            {
                var write = new UpdateOneModel<BsonDocument>(info.ArgAt<FilterDefinition<BsonDocument>>(0), info.ArgAt<UpdateDefinition<BsonDocument>>(1));
                _directWrites.Add(write);
                _written.Add(write);
                return Task.FromResult<UpdateResult>(new UpdateResult.Acknowledged(1, 1, null));
            });
    }

    ISinkCollections CreateFixedCollections(ReadModelDefinition readModel)
    {
        _collections = new SinkCollections(readModel, new MongoClient().GetDatabase("specs"));
        return new FixedCollections(_collection, _collections);
    }

    ISinkCollections CreateRoutedCollections(ReadModelDefinition readModel)
    {
        var names = SinkCollectionNames.For(readModel.ContainerName);
        var database = Substitute.For<IMongoDatabase>();
        var databaseNamespace = new DatabaseNamespace("specs");
        database.DatabaseNamespace.Returns(databaseNamespace);
        _collection.CollectionNamespace.Returns(new CollectionNamespace(databaseNamespace, names.Primary));
        database.GetCollection<BsonDocument>(names.Primary, Arg.Any<MongoCollectionSettings>()).Returns(_collection);

        _replayCollection = Substitute.For<IMongoCollection<BsonDocument>>();
        _replayCollection.CollectionNamespace.Returns(new CollectionNamespace(databaseNamespace, names.Replay));
        database.GetCollection<BsonDocument>(names.Replay, Arg.Any<MongoCollectionSettings>()).Returns(_replayCollection);
        var indexes = Substitute.For<IMongoIndexManager<BsonDocument>>();
        var cursor = Substitute.For<IAsyncCursor<BsonDocument>>();
        indexes.ListAsync(Arg.Any<CancellationToken>()).Returns(cursor);
        _replayCollection.Indexes.Returns(indexes);
        _replayCollection.BulkWriteAsync(Arg.Any<IEnumerable<WriteModel<BsonDocument>>>(), Arg.Any<BulkWriteOptions>(), Arg.Any<CancellationToken>())
            .Returns(info => WriteBatch(info.ArgAt<IEnumerable<WriteModel<BsonDocument>>>(0).ToArray()));

        _collections = new SinkCollections(readModel, database);
        return _collections;
    }

    protected Task<IEnumerable<FailedPartition>> Apply(Key key, int count, ulong sequenceNumber) =>
        _sink.ApplyChanges(key, Changes(count), sequenceNumber);

    protected Task<SinkWriteResult> WriteFor(SinkEvent sinkEvent, Key document, int count) =>
        _sink.ApplyChangesFor(sinkEvent, document, Changes(count), sinkEvent.Position, SinkWriteMode.Always, immediately: false);

    protected async Task QueueEvent(string owner, Key partition, Key document, ulong position, int count)
    {
        using var sinkEvent = (await _sink.BeginEvent(owner, partition, position, sharesDocuments: true))!;
        await WriteFor(sinkEvent, document, count);
        sinkEvent.End();
    }

    protected static Changeset<AppendedEvent, ExpandoObject> Changes(int count)
    {
        var state = new ExpandoObject();
        ((IDictionary<string, object?>)state)["count"] = count;
        var changeset = new Changeset<AppendedEvent, ExpandoObject>(new ObjectComparer(), null!, new ExpandoObject());
        changeset.ReplaceState(state, [new PropertyDifference("count", null, count)]);
        return changeset;
    }

    /// <summary>
    /// Gets the count values written for a key, in the order they reached the collection.
    /// </summary>
    /// <param name="key">The <see cref="Key"/> to get the written values for.</param>
    /// <returns>The written values.</returns>
    protected int[] WrittenValuesFor(Key key) => _written
        .Where(operation => Render(operation.Filter)["_id"] == key.Value.ToString())
        .Select(operation => Render(operation.Update)["$set"]["count"].AsInt32)
        .ToArray();

    static BsonDocument Render(FilterDefinition<BsonDocument> filter) => filter.Render(RenderArgs);

    static BsonDocument Render(UpdateDefinition<BsonDocument> update) => update.Render(RenderArgs).AsBsonDocument;

    static RenderArgs<BsonDocument> RenderArgs => new(BsonSerializer.SerializerRegistry.GetSerializer<BsonDocument>(), BsonSerializer.SerializerRegistry);

    async Task HoldConversion()
    {
        if (!_holdNextConversion) return;

        _holdNextConversion = false;
        _conversionStarted.SetResult();
        await _releaseConversion.Task;
    }

    async Task<BulkWriteResult<BsonDocument>> WriteBatch(WriteModel<BsonDocument>[] operations)
    {
        _batches.Add(operations);
        if (_batches.Count == 1 && _holdFirstFlush)
        {
            _firstFlushStarted.SetResult();
            await _releaseFirstFlush.Task;
        }

        if (_batches.Count == 1 && _throwFirstBatch)
        {
            throw _unexpectedFailure;
        }

        if (_rejectNextBatch)
        {
            _rejectNextBatch = false;
            throw server_errors.Bulk(0, ServerErrorCategory.Uncategorized, server_errors.ValidationFailed, "Document failed validation", operations);
        }

        _written.AddRange(operations.OfType<UpdateOneModel<BsonDocument>>());
        return new BulkWriteResult<BsonDocument>.Acknowledged(operations.Length, 0, 0, 0, 0, operations, []);
    }

    record Model(string Id, int Count);

    sealed class BulkServerUnavailable() : Exception("The server did not answer");

    /// <summary>
    /// Holds one conversion, which is after the sink has planned the write and before it queues or sends it.
    /// </summary>
    /// <param name="sink">The context deciding which conversion to hold.</param>
    /// <param name="inner">The converter doing the work.</param>
    sealed class GatedConverter(a_sink_with_gated_bulk_writes sink, ChangesetConverter inner) : IChangesetConverter, IChangesetConverterWithDirectWrites
    {
        readonly IChangesetConverterWithDirectWrites _inner = inner;

        public async Task<UpdateDefinitionAndArrayFilters> ToUpdateDefinition(Key key, IChangeset<AppendedEvent, ExpandoObject> changeset, EventSequenceNumber eventSequenceNumber)
        {
            await sink.HoldConversion();
            return await inner.ToUpdateDefinition(key, changeset, eventSequenceNumber);
        }

        async Task<UpdateDefinitionAndArrayFilters> IChangesetConverterWithDirectWrites.ToUpdateDefinition(Key key, IChangeset<AppendedEvent, ExpandoObject> changeset, EventSequenceNumber eventSequenceNumber, SinkMultiDocumentWrites directWrites)
        {
            await sink.HoldConversion();
            return await _inner.ToUpdateDefinition(key, changeset, eventSequenceNumber, directWrites);
        }

        IAsyncEnumerable<UpdateDefinitionAndArrayFilters> IChangesetConverterWithDirectWrites.ToUpdatesInOrder(IChangeset<AppendedEvent, ExpandoObject> changeset, ChangesetWriteContext context) =>
            _inner.ToUpdatesInOrder(changeset, context);
    }

    sealed class FixedCollections(IMongoCollection<BsonDocument> collection, SinkCollections inner) : ISinkCollections
    {
        public string PromotingCollectionName => inner.PromotingCollectionName;
        public IMongoCollection<BsonDocument> GetCollection() => collection;
        public IMongoCollection<BsonDocument> GetCollection(string collectionName) => collection;
        public Task BeginReplay(ReplayContext context) => inner.BeginReplay(context);
        public Task ResumeReplay(ReplayContext context) => inner.ResumeReplay(context);
        public Task EndReplay(ReplayContext context) => inner.EndReplay(context);
        public void AbandonReplay() => inner.AbandonReplay();
        public Task PrepareInitialRun() => inner.PrepareInitialRun();
        public Task Remove(ReadModelContainerName collectionName) => inner.Remove(collectionName);
    }
}
