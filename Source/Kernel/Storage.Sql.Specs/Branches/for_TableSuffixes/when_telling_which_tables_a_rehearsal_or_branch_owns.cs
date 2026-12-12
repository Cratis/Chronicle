// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.EntityFrameworkCore;
using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Storage.Sql.Branches.for_TableSuffixes;

public class when_telling_which_tables_a_rehearsal_or_branch_owns : Specification
{
    static readonly BranchSuffix _rehearsal = BranchScope.ForRehearsal("tenant", "Staging").Suffix;
    static readonly BranchSuffix _branchOfMain = BranchScope.ForBranch("tenant", BranchOrigin.Main, "simulation").Suffix;
    static readonly BranchSuffix _branchOfRehearsal = BranchScope.ForBranch("tenant", "Staging", "simulation").Suffix;
    static readonly string _long = new('t', 120);

    [Fact] void should_own_its_suffixed_table() => TableSuffixes.Owns("Observers~staging", _rehearsal).ShouldBeTrue();
    [Fact] void should_own_its_clipped_table() => TableSuffixes.Owns(TableSuffixes.Name(_rehearsal, _long, DatabaseType.PostgreSql), _rehearsal).ShouldBeTrue();
    [Fact] void should_not_own_main_s_table() => TableSuffixes.Owns("Observers", _rehearsal).ShouldBeFalse();
    [Fact] void should_own_a_table_of_a_branch_of_the_rehearsal_only_as_that_branch() => TableSuffixes.Owns($"Observers~{_branchOfRehearsal.Value}", _branchOfRehearsal).ShouldBeTrue();
    [Fact] void should_not_give_a_branch_of_main_the_tables_of_the_branch_of_a_rehearsal_with_the_same_identifier() => TableSuffixes.Owns($"Observers~{_branchOfRehearsal.Value}", _branchOfMain).ShouldBeFalse();
    [Fact] void should_not_give_the_rehearsal_the_tables_of_its_branches() => TableSuffixes.Owns($"Observers~{_branchOfRehearsal.Value}", _rehearsal).ShouldBeFalse();
    [Fact] void should_fit_a_long_name_within_the_postgresql_limit() => System.Text.Encoding.UTF8.GetByteCount(TableSuffixes.Name(_rehearsal, _long, DatabaseType.PostgreSql)).ShouldBeLessThanOrEqual(63);
    [Fact] void should_not_suffix_a_name_twice() => TableSuffixes.Name(_rehearsal, "Observers~staging", DatabaseType.Sqlite).ShouldEqual("Observers~staging");
    [Fact] void should_leave_main_s_names() => TableSuffixes.Name(BranchSuffix.None, "Observers", DatabaseType.Sqlite).ShouldEqual("Observers");
}
