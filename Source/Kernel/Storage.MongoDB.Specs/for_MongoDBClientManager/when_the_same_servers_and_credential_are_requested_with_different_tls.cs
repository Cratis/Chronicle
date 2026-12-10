// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBClientManager;

public class when_the_same_servers_and_credential_are_requested_with_different_tls : given.a_client_manager
{
    IMongoClient _first;
    IMongoClient _second;

    void Because()
    {
        var withTls = CreateSettings();
        withTls.UseTls = true;
        _first = _manager.Acquire(CreateSettings());
        _second = _manager.Acquire(withTls);
    }

    [Fact] void should_not_share_a_client() => ReferenceEquals(_first, _second).ShouldBeFalse();
}
