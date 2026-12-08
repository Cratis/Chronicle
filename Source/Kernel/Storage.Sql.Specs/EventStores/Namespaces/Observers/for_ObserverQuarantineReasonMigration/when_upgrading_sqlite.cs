// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore.Concepts;
using Cratis.Chronicle.Storage.Observation;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Observers.for_ObserverQuarantineReasonMigration;

public class when_upgrading_sqlite : Specification
{
    ObserverQuarantineReason _legacyReason;
    readonly Guid _episode = Guid.NewGuid();
    Guid? _legacyEpisode;
    Guid? _recordedEpisode;
    ObserverQuarantineReason _recordedReason;

    async Task Because()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        await using var context = new NamespaceDbContext(new DbContextOptionsBuilder<NamespaceDbContext>()
            .UseSqlite(connection).AddConceptAsSupport().WithoutServiceProviderCaching().Options);
        await context.Database.ExecuteSqlRawAsync("CREATE TABLE Observers (Id TEXT NOT NULL PRIMARY KEY)");
        await context.Database.ExecuteSqlRawAsync("INSERT INTO Observers (Id) VALUES ('legacy-observer')");

        var migration = new Migrations.v20_0_7 { ActiveProvider = context.Database.ProviderName };
        foreach (var command in context.GetService<IMigrationsSqlGenerator>().Generate(migration.UpOperations))
        {
            await context.Database.ExecuteSqlRawAsync(command.CommandText);
        }

        var row = context.Observers.Where(observer => observer.Id == (Concepts.Observation.ObserverId)"legacy-observer");
        var reason = await row.Select(observer => observer.QuarantineReason).SingleAsync();
        _legacyReason = new ObserverState { Id = "legacy-observer", QuarantineReason = reason }.ToKernel().QuarantineReason;
        _legacyEpisode = await row.Select(observer => observer.QuarantineReasonEpisodeId).SingleAsync();
        await row.ExecuteUpdateAsync(update => update
            .SetProperty(observer => observer.QuarantineReason, ObserverQuarantineReason.CursorAheadOfTail)
            .SetProperty(observer => observer.QuarantineReasonEpisodeId, _episode));
        _recordedReason = (await row.Select(observer => observer.QuarantineReason).SingleAsync())!.Value;
        _recordedEpisode = await row.Select(observer => observer.QuarantineReasonEpisodeId).SingleAsync();
    }

    [Fact] void should_preserve_the_legacy_observer_without_a_quarantine_reason() => _legacyReason.ShouldEqual(ObserverQuarantineReason.None);
    [Fact] void should_leave_the_legacy_reason_unbound() => _legacyEpisode.ShouldBeNull();
    [Fact] void should_allow_recording_the_quarantine_reason() => _recordedReason.ShouldEqual(ObserverQuarantineReason.CursorAheadOfTail);
    [Fact] void should_allow_binding_the_reason_to_an_episode() => _recordedEpisode.ShouldEqual((Guid?)_episode);
}
