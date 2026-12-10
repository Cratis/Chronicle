// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using Cratis.Chronicle.Storage.Occurrences;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Occurrences.for_OccurrencesStorage;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class when_reading_a_snapshot_window(ReplicaSetMongoDBFixture fixture) : given.an_occurrence_storage(fixture)
{
    readonly OccurrenceId _leasedId = new(Guid.NewGuid().ToString("N"));
    readonly OccurrenceId _recentId = new(Guid.NewGuid().ToString("N"));
    readonly OccurrenceId _newestId = new(Guid.NewGuid().ToString("N"));
    IEnumerable<Occurrence> _window;

    async Task Establish()
    {
        await _storage.Record(_occurrence);
        var claimed = (await _storage.Claim(_trigger, "worker", _now, TimeSpan.FromMinutes(1), 1, 10)).Single();
        await _storage.Fail(new(claimed.Id, claimed.Epoch), "retry", _now.AddMinutes(5));
        await _storage.Record(_occurrence with { Id = _leasedId, State = OccurrenceState.Leased, LeaseExpiry = _now });
        await _storage.Record(_occurrence with { Id = new(Guid.NewGuid().ToString("N")), State = OccurrenceState.Skipped, Due = _now.AddMinutes(-1), RecordedAt = _now.AddMinutes(10) });
        await _storage.Record(_occurrence with { Id = new(Guid.NewGuid().ToString("N")), State = OccurrenceState.Completed });
        await _storage.Record(_occurrence with { Id = _recentId, State = OccurrenceState.Quarantined, RecordedAt = _now.AddMinutes(1) });
        await _storage.Record(_occurrence with { Id = _newestId, State = OccurrenceState.Completed, Due = _now.AddMinutes(2) });
        await _storage.Record(_occurrence with { Id = new(Guid.NewGuid().ToString("N")), Trigger = new("other-trigger"), State = OccurrenceState.Completed, RecordedAt = _now.AddMinutes(3) });

        // A terminal document written before claim order was stored.
        await _database.GetCollection<BsonDocument>(WellKnownCollectionNames.Occurrences).UpdateOneAsync(
            Builders<BsonDocument>.Filter.Eq("_id", _newestId.Value), Builders<BsonDocument>.Update.Unset("claimOrder"));
    }

    async Task Because() => _window = await Recreate().GetWindowForTrigger(_trigger, 2);

    [Fact] void should_keep_all_live_rows_and_the_two_newest_terminal_rows_for_the_trigger() => _window.Select(row => row.Id).ShouldContainOnly(_occurrence.Id, _leasedId, _recentId, _newestId);
    [Fact] void should_return_the_current_retry_instant() => _window.Single(row => row.Id == _occurrence.Id).NextAttempt.ShouldEqual(_now.AddMinutes(5));
    [Fact] void should_keep_the_lease_expiring_at_the_read_boundary() => _window.Single(row => row.Id == _leasedId).LeaseExpiry.ShouldEqual(_now);
}
