// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches.for_BranchMerger.when_merging;

public class a_rehearsal_that_does_not_allow_it : given.a_branch_merger
{
    Exception _error;

    void Establish()
    {
        _rehearsal = BranchDescriptor.ForRehearsal("staging", false, _now);
        _rehearsalEvents.Add(EventFor("order-1", 0, Watermark(4)));
    }

    async Task Because() => _error = await Catch.Exception(() => _merger.Merge(EventStore, _scope, []));

    [Fact] void should_refuse_it() => _error.ShouldBeOfExactType<RehearsalMergeNotAllowed>();
    [Fact] void should_merge_nothing() => _appended.ShouldBeEmpty();
}
