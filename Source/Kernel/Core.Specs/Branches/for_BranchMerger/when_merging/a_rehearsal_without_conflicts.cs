// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Branches.for_BranchMerger.when_merging;

public class a_rehearsal_without_conflicts : given.a_branch_merger
{
    int _merged;

    void Establish()
    {
        _originEvents.Add(EventFor("order-1", 4));
        _rehearsalEvents.Add(EventFor("order-1", 0, Watermark(4)));
        _rehearsalEvents.Add(EventFor("order-2", 1, Watermark(4)));
    }

    async Task Because() => _merged = await _merger.Merge(EventStore, _scope, []);

    [Fact] void should_merge_every_event() => _merged.ShouldEqual(2);
    [Fact] void should_append_them_to_the_origin() => _appended.SelectMany(_ => _).Select(_ => _.EventSourceId.Value).ShouldContainOnly("order-1", "order-2");
    [Fact] void should_record_where_each_came_from() => _appended.SelectMany(_ => _).Select(_ => BranchProvenance.MergedFrom(_.Causation!)).ShouldEachConformTo(_ => _ == _scope.ScopedNamespace);
    [Fact] void should_not_carry_the_watermark_into_the_origin() => _appended.SelectMany(_ => _).ShouldEachConformTo(_ => BranchProvenance.WatermarkOf(_.Causation!) == null);
    [Fact] void should_expect_the_origin_as_the_rehearsal_saw_it() => _appendedScopes[0].Scopes[(EventSourceId)"order-1"].SequenceNumber.ShouldEqual(new EventSequenceNumber(4));
    [Fact] void should_remove_storage_through_the_cleanup_grain_before_releasing_the_fence() => Received.InOrder(() =>
    {
        _ = _catalog.RecordMerge(_scope, 2, _fence.Token);
        _ = _storageCleanup.Remove(_scope);
        _ = _catalog.ReleaseMerge(_scope, _fence.Token);
    });
}
