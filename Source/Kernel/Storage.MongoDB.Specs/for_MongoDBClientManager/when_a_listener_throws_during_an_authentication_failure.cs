// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBClientManager;

public class when_a_listener_throws_during_an_authentication_failure : given.two_connection_scopes
{
    IMongoClient _client;
    Exception? _exception;

    void Establish()
    {
        _resolver.When(resolver => resolver.Invalidate(_firstRequest)).Do(_ => throw new InvalidOperationException());
        _client = _manager.Acquire(_firstSettings);
        _manager.Acquire(_secondSettings);
    }

    void Because() => _exception = Record.Exception(() => _manager.FailureHandlerFor(_client)(AuthenticationFailure()));

    [Fact] void should_attempt_to_invalidate_the_throwing_scope() => _resolver.Received(1).Invalidate(_firstRequest);
    [Fact] void should_still_invalidate_the_other_scope() => _resolver.Received(1).Invalidate(_secondRequest);
    [Fact] void should_not_propagate_the_exception() => _exception.ShouldBeNull();
}
