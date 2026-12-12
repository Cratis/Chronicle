// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_working_in_a_rehearsal;

public class on_sqlite : given.a_rehearsal_on_sqlite
{
    [Fact] void should_keep_the_rehearsal_in_the_database_of_its_namespace() => _rehearsalFile.ShouldEqual(_mainFile);
    [Fact] void should_create_no_database_of_its_own() => Directory.GetFiles(_directory, "*staging*").ShouldBeEmpty();
    [Fact] void should_name_the_rehearsal_s_tables_with_its_suffix() => _tables.ShouldContain("EventSequences~staging");
    [Fact] void should_record_the_rehearsal_s_migrations_apart() => _tables.ShouldContain("__EFMigrationsHistory~staging");
    [Fact] void should_keep_main_s_tables() => _tables.ShouldContain("EventSequences");
    [Fact] void should_keep_the_rehearsal_s_jobs_in_suffixed_tables() => _tables.Count(_ => _.EndsWith("~staging", StringComparison.Ordinal)).ShouldBeGreaterThan(_tables.Count(_ => _.StartsWith("EventSequences", StringComparison.Ordinal)) + 2);
    [Fact] void should_give_every_table_of_main_but_the_migration_lock_a_suffixed_twin() => _tables.Where(_ => !_.Contains('~') && !_.StartsWith("sqlite_", StringComparison.Ordinal) && _ != "__EFMigrationsLock").Except(_tables.Where(_ => _.EndsWith("~staging", StringComparison.Ordinal)).Select(_ => _[..^"~staging".Length])).ShouldBeEmpty();

    [Fact]
    async Task should_keep_the_rows_of_main_and_the_rehearsal_apart()
    {
        await using var main = await _database.Namespace(Store, Namespace);
        await using var rehearsal = await _database.Namespace(Store, _rehearsal);
        (await main.DbContext.EventSequences.SingleAsync()).SequenceNumber.ShouldEqual(42UL);
        (await rehearsal.DbContext.EventSequences.SingleAsync()).SequenceNumber.ShouldEqual(7UL);
    }
}
