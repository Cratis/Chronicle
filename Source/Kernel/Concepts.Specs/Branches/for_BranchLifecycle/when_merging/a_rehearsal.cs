// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches.for_BranchLifecycle.when_merging;

public class a_rehearsal : Specification
{
    static readonly DateTimeOffset _now = DateTimeOffset.UnixEpoch;

    [Fact] void should_merge_one_that_allows_it() => BranchLifecycle.Merge(BranchDescriptor.ForRehearsal("Staging", true, _now), _now).Branch.Status.ShouldEqual(BranchStatus.Merged);
    [Fact] void should_refuse_one_that_does_not_allow_it() => Catch.Exception(() => BranchLifecycle.Merge(BranchDescriptor.ForRehearsal("Staging", false, _now), _now)).ShouldBeOfExactType<RehearsalMergeNotAllowed>();
}
