// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Branches.for_BranchMerger.when_merging;

public class a_selection_that_does_not_exist : given.a_branch_merger
{
    Exception _error;

    void Establish() => _rehearsalEvents.Add(EventFor("order-1", 0, Watermark(4)));

    async Task Because() => _error = await Catch.Exception(() => _merger.Merge(EventStore, _scope, [new EventSequenceNumber(0), new EventSequenceNumber(9)]));

    [Fact] void should_reject_the_merge() => _error.ShouldBeOfExactType<BranchMergeSelectionNotFound>();
    [Fact] void should_merge_nothing() => _appended.ShouldBeEmpty();
}
