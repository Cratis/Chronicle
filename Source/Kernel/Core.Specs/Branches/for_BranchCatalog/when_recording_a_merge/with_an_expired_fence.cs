// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_recording_a_merge;

public class with_an_expired_fence : given.a_branch_catalog
{
    static readonly BranchScope _scope = BranchScope.ForBranch("tenant-a", BranchOrigin.Main, "run-1");
    Guid _token;
    Exception _error;

    async Task Establish()
    {
        await StartSimulation();
        _token = (await _catalog.BeginMerge(_scope)).Token;
        _clock.Advance(BranchCatalog.MergeFenceLifetime);
        _appended.Clear();
    }

    async Task Because() => _error = await Catch.Exception(() => _catalog.RecordMerge(_scope, 2, _token));

    [Fact] void should_reject_the_expired_fence() => _error.ShouldBeOfExactType<BranchMergeFenceLost>();
    [Fact] void should_not_record_the_merge() => _appended.ShouldBeEmpty();
}
