// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_recording_a_merge;

public class without_the_current_fence : given.a_branch_catalog
{
    static readonly BranchScope _scope = BranchScope.ForBranch("tenant-a", BranchOrigin.Main, "run-1");
    Guid _stale;

    async Task Establish()
    {
        await StartSimulation();
        _stale = (await _catalog.BeginMerge(_scope)).Token;
        await _catalog.ReleaseMerge(_scope, _stale);
        _appended.Clear();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    async Task should_refuse_to_record_the_merge(bool hasNewFence)
    {
        if (hasNewFence)
        {
            await _catalog.BeginMerge(_scope);
        }

        var token = hasNewFence ? _stale : Guid.Empty;
        (await Catch.Exception(() => _catalog.RecordMerge(_scope, 2, token))).ShouldBeOfExactType<BranchMergeFenceLost>();
        _appended.ShouldBeEmpty();
    }
}
