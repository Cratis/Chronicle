// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using Cratis.Chronicle.Storage.Occurrences;

namespace Cratis.Chronicle.Storage.MongoDB.Occurrences.for_OccurrencesStorage.when_reading_wake_state;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class with_a_failed_claim(ReplicaSetMongoDBFixture fixture) : given.an_occurrence_storage(fixture)
{
    OccurrenceWakeState _state;

    OccurrenceWakeState _before;
    OccurrenceWakeState _after;

    async Task Establish()
    {
        await _storage.Record(_occurrence with { Id = new("retrying"), State = OccurrenceState.Pending });
        var claimed = (await _storage.Claim(_trigger, "worker", _now, TimeSpan.FromMinutes(1), 1, 10)).Single();
        await _storage.Fail(new(claimed.Id, claimed.Epoch), "boom", _now.AddMinutes(5));
    }

    async Task Because()
    {
        var storage = Recreate();
        _before = await storage.GetWakeState(_trigger, _now);
        _after = await storage.GetWakeState(_trigger, _now.AddMinutes(5));
    }

    [Fact] void should_not_be_claimable_before_the_retry_is_due() => _before.Claimable.ShouldEqual(0);
    [Fact] void should_report_the_retry_instant() => _before.NextWake.ShouldEqual(_now.AddMinutes(5));
    [Fact] void should_be_claimable_once_the_retry_is_due() => _after.Claimable.ShouldEqual(1);
}
