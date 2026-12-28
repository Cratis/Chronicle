// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Branches.for_BranchMerger.when_merging;

public class and_the_rehearsal_origin_closes_during_conflict_validation : given.a_branch_merger
{
    protected override BranchScope Scope => BranchScope.ForBranch("tenant-a", "Staging", "run-1");

    void Establish()
    {
        _rehearsal = BranchDescriptor.ForBranch("simulation", "run-1", "Staging", 4, [], new(TimeSpan.FromHours(1), TimeSpan.FromMinutes(5)), _now, 4);
        _rehearsalEvents.Add(EventFor("order-1", 5, Watermark(4)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    async Task should_reject_the_merge_without_reopening_the_origin(bool isOldReceiver)
    {
        var originClosed = false;
        var registered = false;
        var cursor = Substitute.For<IEventCursor>();
        cursor.Current.Returns([EventFor("order-1", 7)]);
        cursor.MoveNext().Returns(_ =>
        {
            if (originClosed) return false;
            originClosed = true;
            return true;
        });
        _originLog.GetFromSequenceNumber(Arg.Any<EventSequenceNumber>(), (EventSourceId)"order-1").Returns(cursor);
        _originSequence.When(RenewalOn).Do(_ => registered |= isOldReceiver && originClosed);

        (await Catch.Exception(() => _merger.Merge(EventStore, Scope, []))).ShouldBeOfExactType<BranchMergeConflicts>();

        registered.ShouldBeFalse();
        await _originSequence.Received(3).FenceForMerge(_fence.Token, Arg.Is<IReadOnlyCollection<EventSourceId>>(sources => sources.Contains((EventSourceId)"order-1")));
        await RenewalOn(_originSequence.DidNotReceive());
        await EventBatchOn(_originSequence.DidNotReceive());
    }
}
