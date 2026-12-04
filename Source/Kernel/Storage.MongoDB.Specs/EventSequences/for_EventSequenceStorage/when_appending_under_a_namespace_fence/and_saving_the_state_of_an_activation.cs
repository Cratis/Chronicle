// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.EventSequences.for_EventSequenceStorage.when_appending_under_a_namespace_fence;

public class and_saving_the_state_of_an_activation : given.a_fenced_append_storage
{
    readonly List<IClientSessionHandle> _stateSessions = [];
    IMongoCollection<EventSequenceState> _states;
    Exception _retired;

    void Establish()
    {
        _states = Substitute.For<IMongoCollection<EventSequenceState>>();
        _database.GetCollection<EventSequenceState>(WellKnownCollectionNames.EventSequences).Returns(_states);
        _states.UpdateOneAsync(Arg.Any<IClientSessionHandle>(), Arg.Any<FilterDefinition<EventSequenceState>>(), Arg.Any<UpdateDefinition<EventSequenceState>>(), Arg.Any<UpdateOptions>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _stateSessions.Add(call.Arg<IClientSessionHandle>());
                return Task.FromResult<UpdateResult>(new UpdateResult.Acknowledged(1, 1, null));
            });
    }

    async Task Because()
    {
        await _storage.SaveState(_context, new());
        _matches = 0;
        _retired = await Catch.Exception(() => _storage.SaveState(_context, new()));
    }

    [Fact] void should_save_the_state_of_the_open_incarnation_in_the_fenced_transaction() => _stateSessions.ShouldContainOnly(_sessions[0]);
    [Fact] void should_refuse_the_state_of_a_retired_activation() => _retired.ShouldBeOfExactType<NamespaceCommitRejected>();
    [Fact] void should_never_save_outside_a_transaction() => _states.DidNotReceive().UpdateOneAsync(Arg.Any<FilterDefinition<EventSequenceState>>(), Arg.Any<UpdateDefinition<EventSequenceState>>(), Arg.Any<UpdateOptions>(), Arg.Any<CancellationToken>());
}
