// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.Observation;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Observation.for_ObserverStateStorage.when_saving;

public class and_another_owner_holds_the_identifier : given.an_observer_insert_collision
{
    void Establish()
    {
        var cursor = Substitute.For<IAsyncCursor<ObserverState>>();
        cursor.MoveNextAsync(Arg.Any<CancellationToken>()).Returns(true, false);
        cursor.Current.Returns([new ObserverState { Id = "observer", Owner = EventSequenceId.Outbox, Revision = Guid.CreateVersion7() }]);
        _collection.FindAsync(Arg.Any<FilterDefinition<ObserverState>>(), Arg.Any<FindOptions<ObserverState, ObserverState>>(), Arg.Any<CancellationToken>())
            .Returns(cursor);
    }

    async Task Because() => _result = await _storage.Save(new() { Identifier = "observer" }, EventSequenceId.Log, ObserverStateRevision.Absent);

    [Fact] void should_refuse_the_losing_insert() => _result.ShouldEqual(ObserverStateSaveResult.Conflict);
    [Fact] async Task should_not_reapply_the_insert_as_an_update() => await _collection.DidNotReceive().UpdateOneAsync(
        Arg.Any<FilterDefinition<ObserverState>>(), Arg.Any<UpdateDefinition<ObserverState>>(), Arg.Any<UpdateOptions>(), Arg.Any<CancellationToken>());
}
