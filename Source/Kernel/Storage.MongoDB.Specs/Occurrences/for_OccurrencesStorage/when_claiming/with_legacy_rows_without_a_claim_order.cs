// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using Cratis.Chronicle.Storage.Occurrences;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Occurrences.for_OccurrencesStorage.when_claiming;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class with_legacy_rows_without_a_claim_order(ReplicaSetMongoDBFixture fixture) : given.an_occurrence_storage(fixture)
{
    Occurrence _later;
    Occurrence _firstClaim;
    Occurrence _secondClaim;
    long _laterOrder;

    async Task Establish()
    {
        _later = _occurrence with { Id = new(Guid.NewGuid().ToString("N")), RecordedAt = _now.AddSeconds(1) };
        await _storage.Record(_later);
        await _storage.Record(_occurrence);
        await _database.GetCollection<BsonDocument>("occurrences").UpdateManyAsync(
            Builders<BsonDocument>.Filter.Eq("trigger", _trigger.Value), Builders<BsonDocument>.Update.Unset("claimOrder"));
    }

    async Task Because()
    {
        _firstClaim = (await _storage.Claim(_trigger, "worker", _now, TimeSpan.FromMinutes(1), 1, 1)).Single();
        var laterDocument = await _database.GetCollection<BsonDocument>("occurrences").Find(Builders<BsonDocument>.Filter.Eq("_id", _later.Id.Value)).SingleAsync();
        _laterOrder = laterDocument["claimOrder"].AsInt64;
        await _storage.Complete(new(_firstClaim.Id, _firstClaim.Epoch));
        _secondClaim = (await Recreate().Claim(_trigger, "worker", _now, TimeSpan.FromMinutes(1), 1, 1)).Single();
    }

    [Fact] void should_claim_legacy_rows_in_order_without_claiming_them_twice() => new[] { _firstClaim.Id, _secondClaim.Id }.SequenceEqual([_occurrence.Id, _later.Id]).ShouldBeTrue();
    [Fact] void should_backfill_rows_outside_the_first_window() => _laterOrder.ShouldEqual(_later.RecordedAt.UtcTicks);
}
