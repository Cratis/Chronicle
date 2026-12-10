// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using Cratis.Chronicle.Storage.Occurrences;

namespace Cratis.Chronicle.Storage.MongoDB.Occurrences.for_OccurrencesStorage.when_claiming;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class with_expired_leases_and_no_spare_capacity(ReplicaSetMongoDBFixture fixture) : given.an_occurrence_storage(fixture)
{
    Occurrence _reclaimed;

    async Task Establish()
    {
        for (var index = 0; index < 3; index++)
        {
            await _storage.Record(_occurrence with { Id = new(Guid.NewGuid().ToString("N")), RecordedAt = _now.AddMinutes(-1) });
        }

        await _storage.Record(_occurrence with { State = OccurrenceState.Leased, LeaseExpiry = _now.AddSeconds(-1), Epoch = 4 });
    }

    async Task Because() => _reclaimed = (await _storage.Claim(_trigger, "worker", _now, TimeSpan.FromMinutes(1), 3, 1)).Single();

    [Fact] void should_reclaim_only_the_expired_lease() => _reclaimed.Id.ShouldEqual(_occurrence.Id);
    [Fact] void should_increment_its_epoch() => _reclaimed.Epoch.ShouldEqual(5L);
}
