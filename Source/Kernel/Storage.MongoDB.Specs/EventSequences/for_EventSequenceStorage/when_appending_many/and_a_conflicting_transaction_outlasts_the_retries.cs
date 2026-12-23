// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.EventSequences;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.EventSequences.for_EventSequenceStorage.when_appending_many;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class and_a_conflicting_transaction_outlasts_the_retries(ReplicaSetMongoDBFixture fixture) : given.a_batch_behind_an_open_transaction(fixture)
{
    Exception _error;

    Task Establish() => _rawEvents.InsertOneAsync(_blocker, new BsonDocument("_id", 1L));

    async Task Because()
    {
        _error = await Catch.Exception(() => _storage.AppendMany([EventAt(0), EventAt(1)]));
        await _blocker.AbortTransactionAsync();
    }

    [Fact] void should_report_that_nothing_was_committed() => _error.ShouldBeOfExactType<EventsNotCommitted>();
    [Fact] void should_attempt_the_transaction_the_bounded_number_of_times() => _conflicts.ShouldEqual(EventSequenceStorage.EffectReceiptTransactionAttempts);
    [Fact] async Task should_append_no_events() => (await _storage.GetCount()).Value.ShouldEqual(0UL);
}
