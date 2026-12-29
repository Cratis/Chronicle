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
using Cratis.Chronicle.Storage.ReadModels;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_ending_a_replay;

/// <summary>
/// The replay collection is claimed only after the final flush. A server that stops during the flush therefore never
/// leaves a claimed collection that is only half built (#7293).
/// </summary>
public class and_the_final_flush_has_not_finished : Specification
{
    readonly Key _key = new("key", ArrayIndexers.NoIndexers);
    readonly TaskCompletionSource _flushing = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource<BulkWriteResult<BsonDocument>> _flush = new(TaskCreationOptions.RunContinuationsAsynchronously);

    ISinkCollections _collections;
    IMongoCollection<BsonDocument> _collection;
    IChangeset<AppendedEvent, ExpandoObject> _changeset;
    ReplayContext _context;
    Sink _sink;
    bool _promotedDuringFlush;

    void Establish()
    {
        var converter = Substitute.For<IMongoDBConverter>();
        converter.ToBsonValue(Arg.Any<Key>()).Returns(info => new BsonString(info.Arg<Key>().Value.ToString()));
        _collection = Substitute.For<IMongoCollection<BsonDocument>>();
        _collection.BulkWriteAsync(Arg.Any<IEnumerable<WriteModel<BsonDocument>>>(), Arg.Any<BulkWriteOptions>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                _flushing.TrySetResult();
                return _flush.Task;
            });
        _collections = Substitute.For<ISinkCollections>();
        _collections.GetCollection().Returns(_collection);
        _changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        _changeset.Changes.Returns([]);
        _changeset.HasBeenRemoved().Returns(true);
        _context = new(new ReadModelType("id", ReadModelGeneration.First), "things", "things-revert", DateTimeOffset.UtcNow);

        var readModel = new ReadModelDefinition(
            "id",
            "things",
            "Things",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            ReadModelObserverIdentifier.Unspecified,
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema> { { ReadModelGeneration.First, new JsonSchema() } },
            []);
        _sink = new Sink(readModel, converter, _collections, Substitute.For<IChangesetConverter>(), Substitute.For<IExpandoObjectConverter>(), Substitute.For<IReadModelChangeStreams>());
    }

    async Task Because()
    {
        await _sink.BeginBulk();
        await _sink.ApplyChanges(_key, _changeset, 1UL);
        var ending = _sink.EndReplay(_context);
        await _flushing.Task.WaitAsync(TimeSpan.FromSeconds(30));
        _promotedDuringFlush = _collections.ReceivedCalls().Any(call => call.GetMethodInfo().Name == nameof(ISinkCollections.EndReplay));
        _flush.SetException(new TimeoutException("the server stopped"));
        await Catch.Exception(() => ending);
    }

    [Fact] void should_not_promote_the_replay() => _promotedDuringFlush.ShouldBeFalse();
}
