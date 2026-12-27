// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;
using MongoDB.Driver.Core.Clusters;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_TimesOfDayAsTextProof;

public class when_another_database_on_a_proved_server_refuses_the_proof : Specification
{
    IMongoDatabase _granted;
    IMongoDatabase _refused;
    TimesOfDayAsTextProof _proof;
    Exception _grantedFailure;
    Exception _refusedFailure;

    void Establish()
    {
        var client = Substitute.For<IMongoClient>();
        var cluster = Substitute.For<ICluster>();
        cluster.ClusterId.Returns(new ClusterId());
        client.Cluster.Returns(cluster);
        _granted = Database(client, "granted");
        _refused = Database(client, "refused");
        _proof = new((_, _) => Task.CompletedTask, (database, _) => database == _refused
            ? Task.FromException(new TimesOfDayAsTextRefused("bypassDocumentValidation is not granted"))
            : Task.CompletedTask);
    }

    async Task Because()
    {
        _grantedFailure = await Catch.Exception(() => _proof.Ensure(_granted));
        _refusedFailure = await Catch.Exception(() => _proof.Ensure(_refused));
    }

    [Fact] void should_accept_the_first_database() => _grantedFailure.ShouldBeNull();
    [Fact] void should_refuse_the_other_database() => _refusedFailure.ShouldBeOfExactType<TimesOfDayAsTextRefused>();

    static IMongoDatabase Database(IMongoClient client, string name)
    {
        var database = Substitute.For<IMongoDatabase>();
        database.Client.Returns(client);
        database.DatabaseNamespace.Returns(new DatabaseNamespace(name));
        return database;
    }
}
