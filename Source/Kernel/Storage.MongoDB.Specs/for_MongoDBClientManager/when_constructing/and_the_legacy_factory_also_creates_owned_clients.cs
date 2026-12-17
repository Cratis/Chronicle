// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.MongoDB;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBClientManager.when_constructing;

public class and_the_legacy_factory_also_creates_owned_clients : Specification
{
    IMongoDBClientFactory _factory;
    IMongoClient _owned;
    IMongoClient _client;

    void Establish()
    {
        _factory = Substitute.For<IMongoDBClientFactory, IMongoDBOwnedClientFactory>();
        _owned = Substitute.For<IMongoClient>();
        ((IMongoDBOwnedClientFactory)_factory).CreateOwned(Arg.Any<MongoClientSettings>()).Returns(_owned);
    }

    void Because() => _client = new MongoDBClientManager(_factory).GetClientFor(new() { Server = new MongoServerAddress("shared") });

    [Fact] void should_open_the_permanent_client_as_an_owned_client() => _client.ShouldEqual(_owned);
    [Fact] void should_not_use_the_cached_factory() => _factory.DidNotReceive().Create(Arg.Any<MongoClientSettings>());
}
