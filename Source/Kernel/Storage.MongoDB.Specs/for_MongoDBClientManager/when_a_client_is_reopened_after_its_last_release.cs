// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;
using MongoDB.Driver.Core.Events;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBClientManager;

public class when_a_client_is_reopened_after_its_last_release : given.two_connection_scopes
{
    IMongoClient _original;
    Action<ConnectionOpeningFailedEvent> _originalFailure;

    void Establish()
    {
        _original = _manager.Acquire(_firstSettings);
        _originalFailure = _manager.FailureHandlerFor(_original);
    }

    void Because()
    {
        _manager.Release(_original);
        var replacement = _manager.Acquire(_secondSettings);
        _originalFailure(AuthenticationFailure());
        _manager.FailureHandlerFor(replacement)(AuthenticationFailure());
    }

    [Fact] void should_not_invalidate_the_old_scope() => _resolver.DidNotReceive().Invalidate(_firstRequest);
    [Fact] void should_invalidate_the_new_scope_only_for_the_replacement_failure() => _resolver.Received(1).Invalidate(_secondRequest);
}
