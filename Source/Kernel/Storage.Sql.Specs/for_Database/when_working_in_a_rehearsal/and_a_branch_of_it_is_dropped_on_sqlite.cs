// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.for_Database.when_dropping_a_namespace;

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_working_in_a_rehearsal;

public class and_a_branch_of_it_is_dropped_on_sqlite : given.a_rehearsal_on_sqlite
{
    IReadOnlyList<string> _tablesAfterDrop;
    ulong _inRehearsal;

    async Task Because()
    {
        var checkpoint = NamespaceDropCheckpoint.For(_branch);
        await _database.DropNamespace(Store, checkpoint, NamespaceDropCheckpoint.StorageFor(checkpoint));
        _tablesAfterDrop = await Tables(_rehearsalFile);
        _inRehearsal = await SequenceNumberIn(_rehearsal);
    }

    [Fact] void should_drop_the_branch_s_tables() => _tablesAfterDrop.ShouldNotContain(_ => _.EndsWith($"~{_branchScope.Branch.Value}", StringComparison.Ordinal));
    [Fact] void should_keep_the_rehearsal_s_database_and_rows() => _inRehearsal.ShouldEqual(7UL);
}
