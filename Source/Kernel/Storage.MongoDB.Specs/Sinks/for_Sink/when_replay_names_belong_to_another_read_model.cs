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
using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink;

public class when_replay_names_belong_to_another_read_model : Specification
{
    [Theory]
    [InlineData("end", "replay-orders")]
    [InlineData("end", "replay-orders-promoting")]
    [InlineData("begin", "replay-orders")]
    [InlineData("resume", null)]
    public async Task should_discard_the_pending_batch_on_refusal(string transition, string? victimContainer)
    {
        var database = Substitute.For<IMongoDatabase>();
        var registered = Substitute.For<IRegisteredReadModels>();
        var primary = CollectionFor(database, "orders");
        var shadow = CollectionFor(database, "replay-orders");
        var (sink, context, readModel) = CreateSink(database, registered);
        using var disposal = sink;
        var removal = Removal();

        await sink.ResumeReplay(context);
        await sink.ApplyChanges(new Key("replayed", ArrayIndexers.NoIndexers), removal, 1UL);
        var unavailable = new IOException("Definitions temporarily unavailable");
        registered.GetAll().Returns(_ => victimContainer is null
            ? Task.FromException<IEnumerable<ReadModelDefinition>>(unavailable)
            : Task.FromResult<IEnumerable<ReadModelDefinition>>([readModel, readModel with { Identifier = "victim", ContainerName = victimContainer }]));
        registered.ClearReceivedCalls();
        database.ClearReceivedCalls();
        primary.ClearReceivedCalls();
        shadow.ClearReceivedCalls();

        var refusal = await Catch.Exception(() => Transition(sink, context, transition));

        ShouldReportRefusal(refusal, victimContainer, unavailable);
        await sink.EndBulk();
        await registered.Received(1).GetAll();
        database.ReceivedCalls().ShouldBeEmpty();
        primary.ReceivedCalls().ShouldBeEmpty();
        shadow.ReceivedCalls().ShouldBeEmpty();

        if (transition != "end")
        {
            var lateWrite = await Catch.Exception(() => sink.ApplyChanges(new Key("late-replay", ArrayIndexers.NoIndexers), removal, 2UL));
            lateWrite.ShouldBeOfExactType<SinkCollectionOperationRefused>();
            await sink.EndBulk();
            primary.ReceivedCalls().ShouldBeEmpty();
            shadow.ReceivedCalls().ShouldBeEmpty();
            await sink.LeaveReplay();
        }

        await sink.ApplyChanges(new Key("live", ArrayIndexers.NoIndexers), removal, 3UL);
        shadow.ReceivedCalls().ShouldBeEmpty();
        await primary.Received(1).DeleteOneAsync(Arg.Any<FilterDefinition<BsonDocument>>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("begin", false, false)]
    [InlineData("resume", true, false)]
    [InlineData("resume", true, true)]
    [InlineData("end", true, false)]
    public async Task should_flush_the_active_window_while_ownership_is_pending(string transition, bool wasReplaying, bool driverFails)
    {
        var database = Substitute.For<IMongoDatabase>();
        var registered = Substitute.For<IRegisteredReadModels>();
        var primary = CollectionFor(database, "orders");
        var shadow = CollectionFor(database, "replay-orders");
        var (sink, context, readModel) = CreateSink(database, registered);
        using var disposal = sink;
        var destination = wasReplaying ? shadow : primary;
        var other = wasReplaying ? primary : shadow;
        if (driverFails)
        {
            destination.BulkWriteAsync(Arg.Any<IEnumerable<WriteModel<BsonDocument>>>(), Arg.Any<BulkWriteOptions>(), Arg.Any<CancellationToken>())
                .Returns(_ => Task.FromException<BulkWriteResult<BsonDocument>>(new IOException("Driver outcome unavailable")));
        }

        await (wasReplaying ? sink.ResumeReplay(context) : sink.BeginBulk());
        var window = (await sink.FlushBulk()).WindowId;
        await sink.ApplyChanges(new Key("queued", ArrayIndexers.NoIndexers), Removal(), 1UL);
        BulkFlushResult? flushed = null;
        registered.GetAll().Returns(async _ =>
        {
            // Keep the ownership read pending until the concurrent flush has returned its outcome.
            await Task.Yield();
            flushed = await sink.FlushBulk().WaitAsync(TimeSpan.FromSeconds(5));
            await ShouldHaveFlushedOnce(destination, other);
            return [readModel, readModel with { Identifier = "victim", ContainerName = "replay-orders" }];
        });
        registered.ClearReceivedCalls();
        primary.ClearReceivedCalls();
        shadow.ClearReceivedCalls();

        var refusal = await Catch.Exception(() => Transition(sink, context, transition));

        refusal.ShouldBeOfExactType<SinkCollectionOperationRefused>();
        flushed.ShouldNotBeNull();
        ShouldReportFlush(flushed!, window, driverFails);
        await sink.EndBulk();
        (await sink.FlushBulk()).WindowId.ShouldBeNull();
        await ShouldHaveFlushedOnce(destination, other);
        await registered.Received(1).GetAll();
    }

    static void ShouldReportFlush(BulkFlushResult flushed, BulkWindowId? window, bool driverFails)
    {
        window.ShouldNotBeNull();
        flushed.WindowId.ShouldEqual(window);
        if (driverFails)
        {
            var failure = flushed.FailedPartitions.Single();
            failure.EventSourceId.ShouldEqual(new Key("queued", ArrayIndexers.NoIndexers));
            failure.OutcomeUnknown.ShouldBeTrue();
        }
        else
        {
            flushed.FailedPartitions.ShouldBeEmpty();
        }
    }

    static async Task ShouldHaveFlushedOnce(IMongoCollection<BsonDocument> destination, IMongoCollection<BsonDocument> other)
    {
        await destination.Received(1).BulkWriteAsync(Arg.Is<IEnumerable<WriteModel<BsonDocument>>>(writes => writes.Single() is DeleteOneModel<BsonDocument>), Arg.Any<BulkWriteOptions>(), Arg.Any<CancellationToken>());
        other.ReceivedCalls().ShouldBeEmpty();
    }

    static Task Transition(Sink sink, ReplayContext context, string transition) => transition switch
    {
        "begin" => sink.BeginReplay(context),
        "resume" => sink.ResumeReplay(context),
        _ => sink.EndReplay(context)
    };

    static (Sink Sink, ReplayContext Context, ReadModelDefinition Definition) CreateSink(IMongoDatabase database, IRegisteredReadModels registered)
    {
        var readModel = new ReadModelDefinition(
            "orders",
            "orders",
            "Orders",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            ReadModelObserverIdentifier.Unspecified,
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema> { { ReadModelGeneration.First, new JsonSchema() } },
            []);
        registered.GetAll().Returns([readModel]);
        var converter = Substitute.For<IMongoDBConverter>();
        converter.ToBsonValue(Arg.Any<Key>()).Returns(info => new BsonString(info.Arg<Key>().Value.ToString()));
        var collections = new SinkCollections(readModel, database, registeredReadModels: registered);
        var sink = new Sink(readModel, converter, collections, Substitute.For<IChangesetConverter>(), Substitute.For<IExpandoObjectConverter>(), Substitute.For<IReadModelChangeStreams>());
        var context = new ReplayContext(new(readModel.Identifier, ReadModelGeneration.First), readModel.ContainerName, "revert-orders", DateTimeOffset.UnixEpoch);
        return (sink, context, readModel);
    }

    static IChangeset<AppendedEvent, ExpandoObject> Removal()
    {
        var removal = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        removal.Changes.Returns([]);
        removal.HasBeenRemoved().Returns(true);
        return removal;
    }

    static void ShouldReportRefusal(Exception? refusal, string? victimContainer, IOException unavailable)
    {
        if (victimContainer is null)
        {
            refusal.ShouldEqual(unavailable);
        }
        else
        {
            refusal.ShouldBeOfExactType<SinkCollectionOperationRefused>();
            ((SinkCollectionOperationRefused)refusal!).Collection.ShouldEqual(victimContainer);
        }
    }

    static IMongoCollection<BsonDocument> CollectionFor(IMongoDatabase database, string name)
    {
        var collection = Substitute.For<IMongoCollection<BsonDocument>>();
        collection.CollectionNamespace.Returns(new CollectionNamespace(new DatabaseNamespace("read-models"), name));
        database.GetCollection<BsonDocument>(name, Arg.Any<MongoCollectionSettings>()).Returns(collection);
        var indexes = Substitute.For<IMongoIndexManager<BsonDocument>>();
        var cursor = Substitute.For<IAsyncCursor<BsonDocument>>();
        indexes.ListAsync(Arg.Any<CancellationToken>()).Returns(cursor);
        collection.Indexes.Returns(indexes);
        return collection;
    }
}
