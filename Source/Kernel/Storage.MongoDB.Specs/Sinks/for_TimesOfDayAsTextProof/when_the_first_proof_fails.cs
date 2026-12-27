// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Core.Clusters;
using MongoDB.Driver.Core.Connections;
using MongoDB.Driver.Core.Servers;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_TimesOfDayAsTextProof;

public class when_the_first_proof_fails : Specification
{
    IMongoDatabase _database;
    TimesOfDayAsTextProof _proof;
    Exception _firstFailure;
    Exception _nextFailure;
    int _attempts;

    void Establish()
    {
        var client = Substitute.For<IMongoClient>();
        _database = Substitute.For<IMongoDatabase>();
        var cluster = Substitute.For<ICluster>();
        cluster.ClusterId.Returns(new ClusterId());
        client.Cluster.Returns(cluster);
        _database.Client.Returns(client);
        _database.DatabaseNamespace.Returns(new DatabaseNamespace("read-models"));
        var connection = new ConnectionId(new ServerId(new ClusterId(), new DnsEndPoint("localhost", 27017)));
        var error = new MongoCommandException(connection, "raw diagnostics", new BsonDocument("create", "probe"), new BsonDocument("code", 13));
        client.StartSessionAsync(Arg.Any<ClientSessionOptions>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<IClientSessionHandle>(error));
        _proof = new((_, _) => Task.CompletedTask, (database, token) => ++_attempts == 1
            ? TimesOfDayAsTextProof.Prove(database, token)
            : Task.CompletedTask);
    }

    async Task Because()
    {
        _firstFailure = await Catch.Exception(() => _proof.Ensure(_database));
        _nextFailure = await Catch.Exception(() => _proof.Ensure(_database));
    }

    [Fact] void should_refuse_text_times() => _firstFailure.ShouldBeOfExactType<TimesOfDayAsTextRefused>();
    [Fact] void should_identify_the_database() => Assert.Contains("read-models", _firstFailure.Message);
    [Fact] void should_identify_the_required_permission() => Assert.Contains("bypassDocumentValidation", _firstFailure.Message);
    [Fact] void should_not_expose_raw_diagnostics() => Assert.DoesNotContain("raw diagnostics", _firstFailure.ToString());
    [Fact] void should_let_the_next_call_succeed() => _nextFailure.ShouldBeNull();
}
