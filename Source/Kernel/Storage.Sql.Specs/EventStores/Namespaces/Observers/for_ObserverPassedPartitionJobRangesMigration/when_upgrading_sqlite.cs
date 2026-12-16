// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore.Concepts;
using Cratis.Chronicle.Storage.Observation;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using KernelObserverState = Cratis.Chronicle.Storage.Observation.ObserverState;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Observers.for_ObserverPassedPartitionJobRangesMigration;

public class when_upgrading_sqlite : Specification
{
    readonly PassedPartitionJobRange[] _ranges = [new("partition", 12UL, 15UL), new(null, 1UL, 10UL)];
    KernelObserverState _legacyState;
    KernelObserverState _updatedState;

    async Task Because()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        await using var context = new NamespaceDbContext(new DbContextOptionsBuilder<NamespaceDbContext>()
            .UseSqlite(connection).AddConceptAsSupport().WithoutServiceProviderCaching().Options);
        await context.Database.ExecuteSqlRawAsync("CREATE TABLE Observers (Id TEXT NOT NULL PRIMARY KEY, LastHandledEventSequenceNumber INTEGER NOT NULL)");
        await context.Database.ExecuteSqlRawAsync("INSERT INTO Observers (Id, LastHandledEventSequenceNumber) VALUES ('legacy-observer', 42)");

        var migration = new Migrations.v20_0_10 { ActiveProvider = context.Database.ProviderName };
        foreach (var command in context.GetService<IMigrationsSqlGenerator>().Generate(migration.UpOperations))
        {
            await context.Database.ExecuteSqlRawAsync(command.CommandText);
        }

        var row = context.Observers.Where(observer => observer.Id == (Concepts.Observation.ObserverId)"legacy-observer");
        var legacy = await row.Select(observer => new { observer.PassedByPartitionJobs, observer.LastHandledEventSequenceNumber }).SingleAsync();
        _legacyState = new ObserverState
        {
            Id = "legacy-observer",
            PassedByPartitionJobs = legacy.PassedByPartitionJobs,
            LastHandledEventSequenceNumber = legacy.LastHandledEventSequenceNumber
        }.ToKernel();

        var updated = (_legacyState with { PassedByPartitionJobs = _ranges }).ToSql();
        await row.ExecuteUpdateAsync(update => update.SetProperty(observer => observer.PassedByPartitionJobs, updated.PassedByPartitionJobs));
        _updatedState = new ObserverState
        {
            Id = "legacy-observer",
            PassedByPartitionJobs = await row.Select(observer => observer.PassedByPartitionJobs).SingleAsync(),
            LastHandledEventSequenceNumber = legacy.LastHandledEventSequenceNumber
        }.ToKernel();
    }

    [Fact] void should_load_the_legacy_observer_without_passed_ranges() => _legacyState.PassedByPartitionJobs.ShouldBeNull();
    [Fact] void should_keep_the_legacy_cursor() => _legacyState.LastHandledEventSequenceNumber.Value.ShouldEqual(42UL);
    [Fact] void should_restore_both_partition_specific_and_merged_ranges_after_the_upgrade() => _updatedState.PassedByPartitionJobs!.ShouldContainOnly(_ranges);
}
