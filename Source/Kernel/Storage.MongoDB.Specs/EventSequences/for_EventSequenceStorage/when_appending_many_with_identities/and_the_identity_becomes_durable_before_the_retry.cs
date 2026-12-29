// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Monads;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.EventSequences.for_EventSequenceStorage.when_appending_many_with_identities;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class and_the_identity_becomes_durable_before_the_retry(ReplicaSetMongoDBFixture fixture) : given.a_batch_behind_an_open_transaction(fixture)
{
    readonly EventPublication _publication = new("identity", "fingerprint");
    Result<IEnumerable<AppendedEvent>, AppendManyStorageFailure> _result;

    Task Establish() => _collection.InsertOneAsync(
        _blocker,
        new Event(10, CorrelationId.NotSet, [], [], _eventType.Id, DateTimeOffset.UtcNow, EventSourceType.Default, "competing-source", EventStreamType.All, EventStreamId.Default, [], new Dictionary<string, BsonDocument> { ["1"] = new() }, new Dictionary<string, string>(), [])
        {
            PublicationId = _publication.Id,
            PublicationFingerprint = _publication.Fingerprint
        });

    async Task Because() => _result = await _storage.AppendManyWithIdentities([EventAt(0) with { Identity = _publication }]);

    protected override void OnFirstConflict() => _blocker.CommitTransaction();

    [Fact] void should_report_the_stored_event_as_already_durable() => _result.GetError().AsT1.Receipts[_publication.Id].SequenceNumber.Value.ShouldEqual(10UL);
    [Fact] async Task should_not_append_the_event_again() => (await _storage.GetCount()).Value.ShouldEqual(1UL);
}
