// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using Cratis.Chronicle.Storage.Occurrences;

namespace Cratis.Chronicle.Storage.MongoDB.Occurrences.for_OccurrencesStorage.when_reading_exhausted_leases;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class with_a_large_history(ReplicaSetMongoDBFixture fixture) : given.an_occurrence_storage(fixture)
{
    readonly OccurrenceId[] _expected = [new("exhausted-3"), new("exhausted-2"), new("exhausted-1")];
    Occurrence[] _leases;

    async Task Establish()
    {
        await Record(_occurrence with { State = OccurrenceState.Completed, Attempts = 3 }, "completed", 200);
        await Record(_occurrence with { State = OccurrenceState.Quarantined, Attempts = 3 }, "quarantined", 20);
        await Record(_occurrence, "pending", 5);
        await Record(_occurrence with { State = OccurrenceState.Leased, Attempts = 3, LeaseExpiry = _now.AddSeconds(1) }, "live", 2);
        await Record(_occurrence with { State = OccurrenceState.Leased, Attempts = 2, LeaseExpiry = _now.AddSeconds(-10) }, "retryable", 2);
        for (var index = 0; index < 4; index++)
        {
            await _storage.Record(_occurrence with { Id = new($"exhausted-{index}"), State = OccurrenceState.Leased, Attempts = 3, LeaseExpiry = _now.AddSeconds(-index) });
        }

        await _storage.Record(_occurrence with { Id = new("other-exhausted"), Trigger = new("other-trigger"), State = OccurrenceState.Leased, Attempts = 3, LeaseExpiry = _now.AddSeconds(-10) });
    }

    async Task Because() => _leases = (await Recreate().GetExhaustedLeases(_trigger, _now, 3, 3)).ToArray();

    [Fact] void should_return_only_exhausted_expired_leases() => _leases.All(lease => lease.State == OccurrenceState.Leased && lease.LeaseExpiry <= _now && lease.Attempts >= 3).ShouldBeTrue();
    [Fact] void should_return_at_most_the_limit() => _leases.Length.ShouldEqual(3);
    [Fact] void should_order_by_lease_expiry() => _leases.Select(lease => lease.Id).SequenceEqual(_expected).ShouldBeTrue();
    [Fact] void should_not_return_another_trigger() => _leases.All(lease => lease.Trigger == _trigger).ShouldBeTrue();

    async Task Record(Occurrence occurrence, string prefix, int count)
    {
        for (var index = 0; index < count; index++)
        {
            await _storage.Record(occurrence with { Id = new($"{prefix}-{index}") });
        }
    }
}
