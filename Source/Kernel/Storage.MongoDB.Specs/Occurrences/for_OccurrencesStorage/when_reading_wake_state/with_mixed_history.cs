// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using Cratis.Chronicle.Storage.Occurrences;

namespace Cratis.Chronicle.Storage.MongoDB.Occurrences.for_OccurrencesStorage.when_reading_wake_state;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class with_mixed_history(ReplicaSetMongoDBFixture fixture) : given.an_occurrence_storage(fixture)
{
    OccurrenceWakeState _state;

    async Task Establish()
    {
        await _storage.Record(_occurrence with { Id = new("history-done"), State = OccurrenceState.Completed });
        await _storage.Record(_occurrence with { Id = new("due"), State = OccurrenceState.Pending });
        await _storage.Record(_occurrence with { Id = new("retry-exactly-now"), State = OccurrenceState.Pending, NextAttempt = _now });
        await _storage.Record(_occurrence with { Id = new("retry-later"), State = OccurrenceState.Pending, NextAttempt = _now.AddMinutes(5) });
        await _storage.Record(_occurrence with { Id = new("lease-expired-exactly"), State = OccurrenceState.Leased, Attempts = 1, LeaseExpiry = _now });
        await _storage.Record(_occurrence with { Id = new("lease-live"), State = OccurrenceState.Leased, Attempts = 1, LeaseExpiry = _now.AddMinutes(2) });
        await _storage.Record(_occurrence with { Id = new("other-trigger"), Trigger = new("other-trigger"), State = OccurrenceState.Pending });
    }

    async Task Because() => _state = await Recreate().GetWakeState(_trigger, _now);

    [Fact] void should_count_due_pending_and_expired_leases_inclusively() => _state.Claimable.ShouldEqual(3);
    [Fact] void should_report_the_earliest_future_instant() => _state.NextWake.ShouldEqual(_now.AddMinutes(2));
}
