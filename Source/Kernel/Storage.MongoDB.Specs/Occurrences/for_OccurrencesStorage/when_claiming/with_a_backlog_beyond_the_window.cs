// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using Cratis.Chronicle.Storage.Occurrences;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Occurrences.for_OccurrencesStorage.when_claiming;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class with_a_backlog_beyond_the_window(ReplicaSetMongoDBFixture fixture) : given.an_occurrence_storage(fixture)
{
    OccurrenceId _scheduled;
    OccurrenceId _recorded;
    Occurrence[] _claimed;

    async Task Establish()
    {
        _scheduled = new(Guid.NewGuid().ToString("N"));
        _recorded = new(Guid.NewGuid().ToString("N"));
        await _storage.Record(_occurrence with { RecordedAt = _now.AddMinutes(-1), NextAttempt = _now.AddMinutes(5) });
        await _storage.Record(_occurrence with { Id = _scheduled, Due = _now.AddSeconds(-30) });
        await _storage.Record(_occurrence with { Id = _recorded, RecordedAt = _now.AddSeconds(-10), NextAttempt = _now });
        await _database.GetCollection<BsonDocument>("occurrences").InsertOneAsync(new BsonDocument
        {
            { "_id", Guid.NewGuid().ToString("N") }, { "trigger", _trigger.Value }, { "data", "not json" },
            { "state", (int)OccurrenceState.Pending }, { "claimOrder", _now.AddDays(1).UtcTicks },
            { "attempts", 0 }, { "epoch", 0L }, { "owner", BsonNull.Value }, { "expiry", BsonNull.Value },
            { "nextAttempt", BsonNull.Value }, { "lastError", BsonNull.Value }
        });
    }

    async Task Because() => _claimed = (await _storage.Claim(_trigger, "worker", _now, TimeSpan.FromMinutes(1), 2, 2)).ToArray();

    [Fact] void should_claim_only_the_window_in_due_or_recorded_order() => _claimed.Select(occurrence => occurrence.Id).SequenceEqual([_scheduled, _recorded]).ShouldBeTrue();
}
