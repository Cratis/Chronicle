// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.ReadModels;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections;

public class when_replay_names_belong_to_another_read_model : Specification
{
    static readonly ReadModelDefinition _definition = new(
        "orders",
        "orders",
        "Orders",
        ReadModelOwner.Client,
        ReadModelSource.Code,
        ReadModelObserverType.NotSet,
        ReadModelObserverIdentifier.Unspecified,
        SinkDefinition.None,
        new Dictionary<ReadModelGeneration, JsonSchema>(),
        []);

    [Theory]
    [InlineData("begin", "replay-orders", false)]
    [InlineData("resume", "replay-orders-promoting", false)]
    [InlineData("end", "replay-orders", false)]
    [InlineData("begin", "replay-orders", true)]
    [InlineData("resume", "replay-orders", true)]
    [InlineData("end", "replay-orders", true)]
    public async Task should_read_definitions_once_and_leave_the_sink_on_primary_without_mutating_collections(string transition, string victimContainer, bool unavailable)
    {
        var database = Substitute.For<IMongoDatabase>();
        var storage = Substitute.For<IStorage>();
        var definitions = storage.GetEventStore("application").ReadModels;
        definitions.GetAll().Returns([_definition]);
        await using var services = new ServiceCollection().AddSingleton(storage).BuildServiceProvider();
        var collections = new SinkCollections(_definition, database, registeredReadModels: new RegisteredReadModels(services, "application"));
        var context = new ReplayContext(new(_definition.Identifier, ReadModelGeneration.First), _definition.ContainerName, "orders-revert", DateTimeOffset.UnixEpoch);
        await collections.ResumeReplay(context);
        var failure = new InvalidOperationException();
        var victim = _definition with { Identifier = "victim", ContainerName = victimContainer };
        definitions.GetAll().Returns(_ => unavailable ? Task.FromException<IEnumerable<ReadModelDefinition>>(failure) : Task.FromResult<IEnumerable<ReadModelDefinition>>([_definition, victim]));
        definitions.ClearReceivedCalls();
        database.ClearReceivedCalls();

        var error = await Catch.Exception(() => transition switch
        {
            "begin" => collections.BeginReplay(context),
            "resume" => collections.ResumeReplay(context),
            _ => collections.EndReplay(context)
        });

        if (unavailable)
        {
            error.ShouldEqual(failure);
        }
        else
        {
            error.ShouldBeOfExactType<SinkCollectionOperationRefused>();
            ((SinkCollectionOperationRefused)error!).Operation.ShouldEqual(SinkCollectionOperation.Replay);
        }
        database.ReceivedCalls().ShouldBeEmpty();
        collections.GetCollection();
        database.Received(1).GetCollection<BsonDocument>("orders", Arg.Any<MongoCollectionSettings>());
        await definitions.Received(1).GetAll();
    }
}
