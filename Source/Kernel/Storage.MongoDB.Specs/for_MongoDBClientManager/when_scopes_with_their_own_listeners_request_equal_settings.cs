// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBClientManager;

public class when_scopes_with_their_own_listeners_request_equal_settings : given.two_connection_scopes
{
    IMongoClient _first;
    IMongoClient _second;

    void Because()
    {
        _first = _manager.Acquire(_firstSettings);
        _second = _manager.Acquire(_secondSettings);
    }

    [Fact] void should_open_only_one_client() => _ownedFactory.Received(1).CreateOwned(Arg.Any<MongoClientSettings>());
    [Fact] void should_give_both_scopes_the_same_client() => ReferenceEquals(_first, _second).ShouldBeTrue();
}
