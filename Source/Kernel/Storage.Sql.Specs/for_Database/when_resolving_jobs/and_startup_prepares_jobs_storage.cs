// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Storage.Sql.Jobs;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_resolving_jobs;

public class and_startup_prepares_jobs_storage : given.a_sqlite_database
{
    const string Store = "store";
    const string Namespace = "namespace";
    bool _hasJobs;
    bool _hasJobSteps;
    bool _jobsMigrationsApplied;

    async Task Establish()
    {
        await using var scope = await _database.Namespace(Store, Namespace);
    }

    async Task Because()
    {
        await _database.PrepareJobsStorage(Store, Namespace);

        await using var jobs = new JobsDbContext(_database.GetJobsDbContextOptions(Store, Namespace));
        _hasJobs = await jobs.Jobs.AnyAsync();
        _hasJobSteps = await jobs.JobSteps.AnyAsync();
        var appliedMigrations = (await jobs.Database.GetAppliedMigrationsAsync()).ToHashSet();
        _jobsMigrationsApplied = jobs.Database.GetMigrations().All(appliedMigrations.Contains);
    }

    [Fact] void should_make_empty_jobs_tables_queryable_by_the_runtime_context() => (_hasJobs, _hasJobSteps).ShouldEqual((false, false));
    [Fact] void should_record_the_jobs_migration_in_the_runtime_context_history() => _jobsMigrationsApplied.ShouldBeTrue();
}
