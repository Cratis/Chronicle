// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Branches.for_BranchCatalog.when_recording_a_merge;

public class when_the_clock_jumps_during_a_merge : given.a_branch_catalog
{
    static readonly BranchScope _scope = BranchScope.ForBranch("tenant-a", BranchOrigin.Main, "run-1");
    Guid _token;
    Exception _writeError;
    BranchDescriptor _merged;

    async Task Establish()
    {
        await StartSimulation();
        _token = (await _catalog.BeginMerge(_scope)).Token;
    }

    async Task Because()
    {
        _clock.MonotonicTicks += BranchCatalog.MergeFenceLifetime.Ticks - 1;
        _clock.Now += TimeSpan.FromHours(1);
        _writeError = await Catch.Exception(() => _catalog.EnsureWritable(_scope, EventSequenceId.Log));
        _clock.Now = _started - TimeSpan.FromHours(1);
        _merged = await _catalog.RecordMerge(_scope, 2, _token);
    }

    [Fact] void should_keep_refusing_writes_after_the_clock_jumps_forward() => _writeError.ShouldBeOfExactType<BranchIsMerging>();
    [Fact] void should_record_the_merge_after_the_clock_jumps_backward() => _merged.Status.ShouldEqual(BranchStatus.Merged);
}
