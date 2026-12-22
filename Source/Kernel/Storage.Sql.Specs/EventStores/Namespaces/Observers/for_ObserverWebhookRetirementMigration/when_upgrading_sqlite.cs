// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore.Concepts;
using Cratis.Chronicle.Storage.Observation;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using KernelObserverState = Cratis.Chronicle.Storage.Observation.ObserverState;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Observers.for_ObserverWebhookRetirementMigration;

public class when_upgrading_sqlite : Specification
{
    static readonly WebhookRetirement _fault = new("https://receiver.example", DateTimeOffset.UnixEpoch);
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

        var assembly = context.GetService<IMigrationsAssembly>();
        var retirementMigration = assembly.Migrations.Values.Single(type => type.AsType() == typeof(Migrations.v20_1_4));
        var migration = assembly.CreateMigration(retirementMigration, context.Database.ProviderName);
        foreach (var command in context.GetService<IMigrationsSqlGenerator>().Generate(migration.UpOperations))
        {
            await context.Database.ExecuteSqlRawAsync(command.CommandText);
        }

        var row = context.Observers.Where(observer => observer.Id == (Concepts.Observation.ObserverId)"legacy-observer");
        var legacy = await row.Select(observer => new { observer.WebhookRetirement, observer.LastHandledEventSequenceNumber }).SingleAsync();
        _legacyState = new ObserverState
        {
            Id = "legacy-observer",
            WebhookRetirement = legacy.WebhookRetirement,
            LastHandledEventSequenceNumber = legacy.LastHandledEventSequenceNumber
        }.ToKernel();

        var updated = (_legacyState with { WebhookRetirement = _fault }).ToSql();
        await row.ExecuteUpdateAsync(update => update.SetProperty(observer => observer.WebhookRetirement, updated.WebhookRetirement));
        _updatedState = new ObserverState
        {
            Id = "legacy-observer",
            WebhookRetirement = await row.Select(observer => observer.WebhookRetirement).SingleAsync(),
            LastHandledEventSequenceNumber = legacy.LastHandledEventSequenceNumber
        }.ToKernel();
    }

    [Fact] void should_keep_legacy_progress_without_inventing_a_fault()
    {
        _legacyState.WebhookRetirement.ShouldBeNull();
        _legacyState.LastHandledEventSequenceNumber.Value.ShouldEqual(42UL);
    }

    [Fact] void should_accept_a_retained_fault_after_the_upgrade() => _updatedState.WebhookRetirement.ShouldEqual(_fault);
}
