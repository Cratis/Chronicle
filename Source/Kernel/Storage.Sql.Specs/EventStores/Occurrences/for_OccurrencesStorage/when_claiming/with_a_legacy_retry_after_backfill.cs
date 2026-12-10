// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Occurrences;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Occurrences.for_OccurrencesStorage.when_claiming;

public class with_a_legacy_retry_after_backfill : given.an_occurrence_storage
{
    Occurrence _claimed;
    int _scopesOpened;
    long? _claimOrder;

    async Task Establish()
    {
        await _storage.Record(_occurrence with { State = OccurrenceState.Quarantined });
        var id = OccurrenceEntry.From(_occurrence).Id;
        await WithContext(context => context.Set<OccurrenceEntry>().Where(row => row.Id == id)
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.ClaimOrder, (long?)null)));
    }

    async Task Because()
    {
        var claimant = new OccurrencesStorage<NamespaceDbContext>(OpenWithRetry);
        _claimed = (await claimant.Claim(_trigger, "worker", _now, TimeSpan.FromMinutes(1), 1, 1)).Single();
        var id = OccurrenceEntry.From(_occurrence).Id;
        await WithContext(async context => _claimOrder = await context.Set<OccurrenceEntry>().Where(row => row.Id == id).Select(row => row.ClaimOrder).SingleAsync());
    }

    [Fact] void should_claim_the_earlier_retry() => _claimed.Id.ShouldEqual(_occurrence.Id);
    [Fact] void should_persist_the_order_for_the_next_claim() => _claimOrder.ShouldEqual(_occurrence.RecordedAt.UtcTicks);

    async Task<DbContextScope<NamespaceDbContext>> OpenWithRetry()
    {
        // The first scope performs the backfill. Retry before the claim fence and snapshot are opened.
        if (++_scopesOpened == 2)
        {
            (await _storage.RetryQuarantined(_occurrence.Id)).ShouldBeTrue();
            await _storage.Record(_occurrence with { Id = new(Guid.NewGuid().ToString("N")), RecordedAt = _now.AddSeconds(1) });
        }

        return await Open();
    }
}
