// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.EntityFrameworkCore;
using KernelObserverState = Cratis.Chronicle.Storage.Observation.ObserverState;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Observers.for_ObserverStateStorage;

public class when_reading_a_row_with_unknown_alert_columns : given.an_observer_state_storage
{
    readonly ObserverState _original = new()
    {
        Id = "observer",
        AlertLifecycleId = Guid.Parse("11111111-1111-1111-1111-111111111111"),
        AlertRevision = 42
    };

    KernelObserverState _read;
    KernelObserverState _listed;

    async Task Establish()
    {
        await using var context = CreateContext();

        // SQLite supplies the newer values on insert without adding them to the current EF model.
        await context.Database.ExecuteSqlRawAsync("""
            ALTER TABLE "Observers" ADD COLUMN "AlertQuietLifecycleId" TEXT NOT NULL DEFAULT '22222222-2222-2222-2222-222222222222';
            ALTER TABLE "Observers" ADD COLUMN "AlertQuietRevision" INTEGER NOT NULL DEFAULT 4294967297;
            """);
        context.Observers.Add(_original);
        await context.SaveChangesAsync();
    }

    async Task Because()
    {
        _read = await _storage.Get(_original.Id);
        _listed = (await _storage.GetAll()).Single();
    }

    [Fact] void should_keep_the_known_values_when_getting_the_observer() =>
        (_read.Identifier, _read.AlertLifecycleId, _read.AlertRevision).ShouldEqual((_original.Id, _original.AlertLifecycleId, _original.AlertRevision));

    [Fact] void should_keep_the_known_values_when_listing_observers() =>
        (_listed.Identifier, _listed.AlertLifecycleId, _listed.AlertRevision).ShouldEqual((_original.Id, _original.AlertLifecycleId, _original.AlertRevision));
}
