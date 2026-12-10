// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBClientManager;

public class when_authentication_fails_on_a_client_shared_by_two_scopes : given.two_connection_scopes
{
    void Establish()
    {
        _manager.GetClientFor(CreateSettings());
        _manager.Acquire(_firstSettings);
        _manager.Acquire(_firstSettings);
        _manager.Acquire(_secondSettings);
    }

    void Because() => _manager.NotifyFailure(MongoDBClientIdentity.From(_firstSettings), AuthenticationFailure());

    [Fact] void should_invalidate_the_first_scope_once() => _resolver.Received(1).Invalidate(_firstRequest);
    [Fact] void should_invalidate_the_second_scope_once() => _resolver.Received(1).Invalidate(_secondRequest);
}
