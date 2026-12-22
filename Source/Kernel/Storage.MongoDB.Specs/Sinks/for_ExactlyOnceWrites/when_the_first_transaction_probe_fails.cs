// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ExactlyOnceWrites;

public class when_the_first_transaction_probe_fails : Specification
{
    Sink _sink;
    Exception _firstError;
    bool _canGuarantee;

    void Establish()
    {
        var database = Substitute.For<IMongoDatabase>();
        database.RunCommandAsync(Arg.Any<Command<BsonDocument>>(), Arg.Any<ReadPreference>(), Arg.Any<CancellationToken>())
            .Returns(
                _ => Task.FromException<BsonDocument>(new TimeoutException()),
                _ => Task.FromResult(new BsonDocument("setName", "rs0")));

        var collection = Substitute.For<IMongoCollection<BsonDocument>>();
        collection.Database.Returns(database);
        var collections = Substitute.For<ISinkCollections>();
        collections.GetCollection().Returns(collection);

        _sink = new Sink(
            CreateReadModelDefinition(),
            Substitute.For<IMongoDBConverter>(),
            collections,
            Substitute.For<IChangesetConverter>(),
            Substitute.For<IExpandoObjectConverter>(),
            Substitute.For<IReadModelChangeStreams>());
    }

    async Task Because()
    {
        _firstError = await Catch.Exception(async () => await _sink.CanGuaranteeExactlyOnceWrites(ExactlyOnceWrite.Document));
        _canGuarantee = await _sink.CanGuaranteeExactlyOnceWrites(ExactlyOnceWrite.Document);
    }

    [Fact] void should_report_the_failure() => _firstError.ShouldBeOfExactType<TimeoutException>();
    [Fact] void should_probe_again_the_next_time() => _canGuarantee.ShouldBeTrue();

    static ReadModelDefinition CreateReadModelDefinition() =>
        new(
            "test-transaction-probe-read-model",
            "TestTransactionProbeReadModel",
            "transaction_probes",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            ReadModelObserverIdentifier.Unspecified,
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema>
            {
                { ReadModelGeneration.First, new JsonSchema() }
            },
            []);
}
