// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_recording_a_merge;

public class of_a_rehearsal_used_again : given.a_branch_catalog
{
    static readonly BranchScope _scope = BranchScope.ForRehearsal("tenant-a", "Staging");
    BranchDescriptor _again;

    async Task Establish()
    {
        await _catalog.RegisterRehearsal("Staging", true);
        var merged = await _catalog.RecordMerge(_scope, 2);
        await _storage.ClearStorageRemovalPending(merged.Name, merged.Id, merged.LastChanged);
        _appended.Clear();
    }

    async Task Because() => _again = await _catalog.EnsureWritable(_scope);

    [Fact] void should_start_it_fresh() => _again.Status.ShouldEqual(BranchStatus.Active);
    [Fact] void should_register_it_again() => _appended.ShouldContainOnly(new RehearsalRegistered("staging", false));
}
