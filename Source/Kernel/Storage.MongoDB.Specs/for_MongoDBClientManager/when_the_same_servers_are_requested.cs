// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBClientManager;

public class when_the_same_servers_are_requested : given.a_client_manager
{
    IMongoClient _first;
    IMongoClient _second;

    void Because()
    {
        _first = _manager.GetClientFor(new MongoClientSettings { Servers = [new MongoServerAddress("one"), new MongoServerAddress("two")] });
        _second = _manager.GetClientFor(new MongoClientSettings { Servers = [new MongoServerAddress("two"), new MongoServerAddress("one")] });
    }

    [Fact] void should_share_the_client() => ReferenceEquals(_first, _second).ShouldBeTrue();
    [Fact] void should_create_only_one_client() => _ownedFactory.Received(1).CreateOwned(Arg.Any<MongoClientSettings>());
}
