// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.MongoDB;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBClientManager.when_constructing;

public class and_an_owned_factory_is_supplied_separately : Specification
{
    IMongoDBClientFactory _factory;
    IMongoDBOwnedClientFactory _ownedFactory;
    IMongoClient _owned;
    IMongoClient _client;

    void Establish()
    {
        _factory = Substitute.For<IMongoDBClientFactory, IMongoDBOwnedClientFactory>();
        _ownedFactory = Substitute.For<IMongoDBOwnedClientFactory>();
        _owned = Substitute.For<IMongoClient>();
        _ownedFactory.CreateOwned(Arg.Any<MongoClientSettings>()).Returns(_owned);
    }

    void Because() => _client = new MongoDBClientManager(_factory, _ownedFactory).GetClientFor(new() { Server = new MongoServerAddress("shared") });

    [Fact] void should_open_the_permanent_client_with_the_owned_factory() => _client.ShouldEqual(_owned);
    [Fact] void should_not_use_the_legacy_factory() => _factory.DidNotReceive().Create(Arg.Any<MongoClientSettings>());
    [Fact] void should_prefer_the_separate_owned_factory() => ((IMongoDBOwnedClientFactory)_factory).DidNotReceive().CreateOwned(Arg.Any<MongoClientSettings>());
}
