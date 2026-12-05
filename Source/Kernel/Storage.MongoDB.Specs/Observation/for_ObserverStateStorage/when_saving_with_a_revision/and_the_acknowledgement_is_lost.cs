// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using Cratis.Chronicle.Storage.Observation;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Observation.for_ObserverStateStorage.when_saving_with_a_revision;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class and_the_acknowledgement_is_lost(ReplicaSetMongoDBFixture fixture) : given.a_real_observer_state_storage(fixture)
{
    readonly Chronicle.Storage.Observation.ObserverState _snapshot = new() { Identifier = "observer" };
    ObserverStateStorage _writer;
    ObserverStateSaveResult _result;
    ObserverStateRevision _before;
    VersionedObserverState _stored;

    async Task Establish()
    {
        _before = (await _storage.Save(_snapshot, EventSequenceId.Log, ObserverStateRevision.Absent)).Revision!;
        var database = Substitute.For<IEventStoreNamespaceDatabase>();
        var connection = Substitute.For<IMongoCollection<ObserverState>>();
        database.GetObserverStateCollection().Returns(connection);
        connection.WithReadPreference(ReadPreference.Primary).Returns(_collection.WithReadPreference(ReadPreference.Primary));
        connection.UpdateOneAsync(
            Arg.Any<FilterDefinition<ObserverState>>(),
            Arg.Any<UpdateDefinition<ObserverState>>(),
            Arg.Any<UpdateOptions>(),
            Arg.Any<CancellationToken>()).Returns(LoseAcknowledgement);
        _writer = new(database);
    }

    async Task<UpdateResult> LoseAcknowledgement(CallInfo call)
    {
        await _collection.UpdateOneAsync(call.ArgAt<FilterDefinition<ObserverState>>(0), call.ArgAt<UpdateDefinition<ObserverState>>(1));
        throw new MongoException("Acknowledgement lost after the write");
    }

    async Task Because()
    {
        _result = await _writer.Save(_snapshot with { NextEventSequenceNumber = 42 }, EventSequenceId.Log, _before);
        _stored = await _storage.GetVersioned("observer");
    }

    [Fact] void should_report_the_committed_revision() => _result.ShouldEqual(ObserverStateSaveResult.Saved(_stored.Revision));
    [Fact] void should_keep_the_written_snapshot() => _stored.State.NextEventSequenceNumber.Value.ShouldEqual(42UL);
}
