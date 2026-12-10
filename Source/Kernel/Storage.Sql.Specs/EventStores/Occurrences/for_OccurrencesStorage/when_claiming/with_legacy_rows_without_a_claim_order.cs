// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Occurrences;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Occurrences.for_OccurrencesStorage.when_claiming;

public class with_legacy_rows_without_a_claim_order : given.an_occurrence_storage
{
    Occurrence _later;
    Occurrence _firstClaim;
    Occurrence _secondClaim;
    long? _laterOrder;

    async Task Establish()
    {
        _later = _occurrence with { Id = new(Guid.NewGuid().ToString("N")), RecordedAt = _now.AddSeconds(1) };
        await _storage.Record(_later);
        await _storage.Record(_occurrence);
        var trigger = OccurrenceEntry.From(_occurrence).Trigger;
        await WithContext(context => context.Set<OccurrenceEntry>().Where(row => row.Trigger == trigger)
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.ClaimOrder, (long?)null)));
    }

    async Task Because()
    {
        await WithContext(context => context.Database.MigrateAsync());
        _firstClaim = (await _storage.Claim(_trigger, "worker", _now, TimeSpan.FromMinutes(1), 1, 1)).Single();
        var id = OccurrenceEntry.From(_later).Id;
        await WithContext(async context => _laterOrder = await context.Set<OccurrenceEntry>().Where(row => row.Id == id).Select(row => row.ClaimOrder).SingleAsync());
        await _storage.Complete(new(_firstClaim.Id, _firstClaim.Epoch));
        _secondClaim = (await Recreate().Claim(_trigger, "worker", _now, TimeSpan.FromMinutes(1), 1, 1)).Single();
    }

    [Fact] void should_claim_legacy_rows_in_order_after_migrating_again() => new[] { _firstClaim.Id, _secondClaim.Id }.SequenceEqual([_occurrence.Id, _later.Id]).ShouldBeTrue();
    [Fact] void should_backfill_rows_outside_the_first_window() => _laterOrder.ShouldEqual(_later.RecordedAt.UtcTicks);
}
