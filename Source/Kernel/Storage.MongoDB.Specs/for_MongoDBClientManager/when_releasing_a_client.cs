// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.MongoDB;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBClientManager;

public class when_releasing_a_client : Specification
{
    [Fact]
    void should_retire_the_old_password_only_after_the_last_reference()
    {
        var manager = CreateManager();
        var previous = Settings("previous");
        var oldClient = manager.Acquire(previous);
        var shared = manager.Acquire(previous);
        var newClient = manager.Acquire(Settings("current"));

        manager.Release(oldClient);
        oldClient.DidNotReceive().Dispose();
        var stillShared = manager.Acquire(previous);
        manager.Release(stillShared);
        manager.Release(shared);
        manager.Release(shared);
        var reopened = manager.Acquire(previous);

        ReferenceEquals(oldClient, shared).ShouldBeTrue();
        ReferenceEquals(oldClient, stillShared).ShouldBeTrue();
        ReferenceEquals(oldClient, newClient).ShouldBeFalse();
        ReferenceEquals(oldClient, reopened).ShouldBeFalse();
        oldClient.Received(1).Dispose();
        newClient.DidNotReceive().Dispose();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    void should_keep_a_permanent_client_regardless_of_acquisition_order(bool permanentFirst)
    {
        var manager = CreateManager();
        var settings = Settings("example");
        var first = permanentFirst ? manager.GetClientFor(settings) : manager.Acquire(settings);
        var second = permanentFirst ? manager.Acquire(settings) : manager.GetClientFor(settings);

        manager.Release(first);

        ReferenceEquals(first, second).ShouldBeTrue();
        first.DidNotReceive().Dispose();
    }

    static MongoDBClientManager CreateManager()
    {
        var permanent = Substitute.For<IMongoDBClientFactory>();
        permanent.Create(Arg.Any<MongoClientSettings>()).Returns(_ => Substitute.For<IMongoClient>());
        var owned = Substitute.For<IMongoDBOwnedClientFactory>();
        owned.CreateOwned(Arg.Any<MongoClientSettings>()).Returns(_ => Substitute.For<IMongoClient>());
        return new(permanent, owned);
    }

    static MongoClientSettings Settings(string password) => new()
    {
        Server = new MongoServerAddress("shared"),
        Credential = MongoCredential.CreateCredential("admin", "tenant", password)
    };
}
