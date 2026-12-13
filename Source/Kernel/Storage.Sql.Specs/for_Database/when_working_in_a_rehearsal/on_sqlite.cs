// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_working_in_a_rehearsal;

public class on_sqlite : given.a_rehearsal_on_sqlite
{
    ulong _main;
    ulong _inRehearsal;
    ulong _inBranch;

    async Task Because()
    {
        _main = await SequenceNumberIn(Namespace);
        _inRehearsal = await SequenceNumberIn(_rehearsal);
        _inBranch = await SequenceNumberIn(_branch);
    }

    [Fact] void should_give_the_rehearsal_a_database_of_its_own() => _rehearsalFile.ShouldNotEqual(_mainFile);
    [Fact] void should_name_the_rehearsal_s_database_with_its_suffix() => Path.GetFileName(_rehearsalFile).ShouldContain("~staging");
    [Fact] void should_keep_main_s_table_names_in_the_rehearsal_s_database() => _rehearsalTables.ShouldContain("EventSequences");
    [Fact] void should_give_the_rehearsal_s_database_every_table_main_s_has_including_jobs() => _mainTables.Except(_rehearsalTables).ShouldBeEmpty();
    [Fact] void should_add_nothing_of_the_rehearsal_to_main_s_database() => _mainTables.ShouldNotContain(_ => _.Contains("staging", StringComparison.Ordinal));
    [Fact] void should_keep_a_branch_of_the_rehearsal_in_the_rehearsal_s_database() => _branchFile.ShouldEqual(_rehearsalFile);
    [Fact] void should_name_the_tables_of_a_branch_of_the_rehearsal_with_the_branch_s_suffix_only() => _rehearsalTables.ShouldContain($"EventSequences~{_branchScope.Branch.Value}");
    [Fact] void should_record_the_migrations_of_a_branch_of_the_rehearsal_apart() => _rehearsalTables.ShouldContain($"__EFMigrationsHistory~{_branchScope.Branch.Value}");
    [Fact] void should_keep_main_s_rows() => _main.ShouldEqual(42UL);
    [Fact] void should_keep_the_rehearsal_s_rows() => _inRehearsal.ShouldEqual(7UL);
    [Fact] void should_keep_the_branch_s_rows() => _inBranch.ShouldEqual(3UL);
}
