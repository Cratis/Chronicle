// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;
using MongoDB.Driver.Core.Clusters;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_TimesOfDayAsTextProof;

public class when_two_callers_check_the_same_server : Specification
{
    readonly TaskCompletionSource _checked = new(TaskCreationOptions.RunContinuationsAsynchronously);
    IMongoDatabase _database;
    TimesOfDayAsTextProof _proof;
    int _proofs;
    bool _bothWaited;

    void Establish()
    {
        var client = Substitute.For<IMongoClient>();
        _database = Substitute.For<IMongoDatabase>();
        var cluster = Substitute.For<ICluster>();
        cluster.ClusterId.Returns(new ClusterId());
        client.Cluster.Returns(cluster);
        _database.Client.Returns(client);
        _database.DatabaseNamespace.Returns(new DatabaseNamespace("read-models"));
        _proof = new((_, _) => Task.CompletedTask, (_, _) =>
        {
            _proofs++;
            return _checked.Task;
        });
    }

    async Task Because()
    {
        var first = _proof.Ensure(_database);
        var second = _proof.Ensure(_database);
        _bothWaited = !first.IsCompleted && !second.IsCompleted;
        _checked.SetResult();
        await Task.WhenAll(first, second);
    }

    [Fact] void should_make_both_callers_wait_for_the_proof() => _bothWaited.ShouldBeTrue();
    [Fact] void should_prove_the_server_once() => _proofs.ShouldEqual(1);
}
