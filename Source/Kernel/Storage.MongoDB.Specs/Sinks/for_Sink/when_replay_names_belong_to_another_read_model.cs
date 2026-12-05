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
        var registered = Substitute.For<IRegisteredReadModels>();
        registered.GetAll().Returns([readModel]);
        var database = Substitute.For<IMongoDatabase>();
        var primary = CollectionFor(database, "orders");
        var shadow = CollectionFor(database, "replay-orders");
        var converter = Substitute.For<IMongoDBConverter>();
        converter.ToBsonValue(Arg.Any<Key>()).Returns(info => new BsonString(info.Arg<Key>().Value.ToString()));
        var collections = new SinkCollections(readModel, database, registeredReadModels: registered);
        using var sink = new Sink(readModel, converter, collections, Substitute.For<IChangesetConverter>(), Substitute.For<IExpandoObjectConverter>(), Substitute.For<IReadModelChangeStreams>());
        var context = new ReplayContext(new(readModel.Identifier, ReadModelGeneration.First), readModel.ContainerName, "revert-orders", DateTimeOffset.UnixEpoch);
        var removal = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        removal.Changes.Returns([]);
        removal.HasBeenRemoved().Returns(true);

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

        var refusal = await Catch.Exception(() => transition switch
        {
            "begin" => sink.BeginReplay(context),
            "resume" => sink.ResumeReplay(context),
            _ => sink.EndReplay(context)
        });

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
