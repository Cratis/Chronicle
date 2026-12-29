// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore.Concepts;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Observation;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Observers.for_LastConcludedReplayJobMigration;

public class when_upgrading_sqlite : Specification
{
    JobId? _legacyJob;

    async Task Because()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        await using var context = new NamespaceDbContext(new DbContextOptionsBuilder<NamespaceDbContext>()
            .UseSqlite(connection).AddConceptAsSupport().WithoutServiceProviderCaching().Options);
        await context.Database.ExecuteSqlRawAsync("CREATE TABLE Observers (Id TEXT NOT NULL PRIMARY KEY)");
        await context.Database.ExecuteSqlRawAsync("INSERT INTO Observers (Id) VALUES ('legacy-observer')");

        var migration = new Migrations.v20_1_8 { ActiveProvider = context.Database.ProviderName };
        foreach (var command in context.GetService<IMigrationsSqlGenerator>().Generate(migration.UpOperations))
        {
            await context.Database.ExecuteSqlRawAsync(command.CommandText);
        }

        var job = await context.Observers.Where(observer => observer.Id == (ObserverId)"legacy-observer")
            .Select(observer => observer.LastConcludedReplayJob).SingleAsync();
        _legacyJob = new ObserverState { Id = "legacy-observer", LastConcludedReplayJob = job }.ToKernel().LastConcludedReplayJob;
    }

    [Fact] void should_load_the_legacy_observer_without_a_concluded_replay_job() => _legacyJob.ShouldBeNull();
}
