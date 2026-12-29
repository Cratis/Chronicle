// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Monads;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.EventSequences.for_EventSequenceStorage.when_appending_many;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class and_a_conflicting_transaction_ends_before_the_retry(ReplicaSetMongoDBFixture fixture) : given.a_batch_behind_an_open_transaction(fixture)
{
    Result<IEnumerable<AppendedEvent>, DuplicateEventSequenceNumber> _result;

    Task Establish() => _rawEvents.InsertOneAsync(_blocker, new BsonDocument("_id", 1L));

    async Task Because() => _result = await _storage.AppendMany([EventAt(0), EventAt(1)]);

    protected override void OnFirstConflict() => _blocker.AbortTransaction();

    [Fact] void should_append_the_batch() => _result.GetResult().Select(_ => _.Context.SequenceNumber.Value).ShouldContainOnly(0UL, 1UL);
    [Fact] void should_have_been_aborted_once() => _conflicts.ShouldEqual(1);
    [Fact] async Task should_store_every_event_once() => (await _storage.GetCount()).Value.ShouldEqual(2UL);
}
