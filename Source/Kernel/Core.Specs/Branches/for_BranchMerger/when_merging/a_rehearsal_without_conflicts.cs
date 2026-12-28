// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Branches.for_BranchMerger.when_merging;

public class a_rehearsal_without_conflicts : given.a_branch_merger
{
    int _merged;
    IEventSequence _secondOrigin;
    IEventSequenceStorage _secondOriginStorage;

    void Establish()
    {
        _originEvents.Add(EventFor("order-1", 4));
        _rehearsalEvents.Add(EventFor("order-1", 0, Watermark(4)));
        _rehearsalEvents.Add(EventFor("order-2", 1, Watermark(4)));
        (_secondOrigin, _secondOriginStorage) = AddSecondOriginSequence("order-3");
    }

    async Task Because() => _merged = await _merger.Merge(EventStore, _scope, []);

    [Fact] void should_merge_every_event() => _merged.ShouldEqual(3);
    [Fact] void should_append_them_to_the_origin() => _appended.SelectMany(_ => _).Select(_ => _.EventSourceId.Value).ShouldContainOnly("order-1", "order-2", "order-3");
    [Fact] void should_record_where_each_came_from() => _appended.SelectMany(_ => _).Select(_ => BranchProvenance.MergedFrom(_.Causation!)).ShouldEachConformTo(_ => _ == _scope.ScopedNamespace);
    [Fact] void should_not_carry_the_watermark_into_the_origin() => _appended.SelectMany(_ => _).ShouldEachConformTo(_ => BranchProvenance.WatermarkOf(_.Causation!) == null);
    [Fact] void should_expect_the_origin_as_the_rehearsal_saw_it() => _appendedScopes[0].Scopes[(EventSourceId)"order-1"].SequenceNumber.ShouldEqual(new EventSequenceNumber(4));
    [Fact] void should_fence_both_origins_before_conflict_validation()
    {
        var firstFence = FirstFenceCall(_originSequence, "order-1", "order-2");
        var secondFence = FirstFenceCall(_secondOrigin, "order-3");
        var firstRead = _originLog.ReceivedCalls().First(call => call.GetMethodInfo().Name == nameof(IEventSequenceStorage.GetFromSequenceNumber)).GetSequenceNumber();
        firstFence.ShouldBeLessThan(secondFence);
        secondFence.ShouldBeLessThan(firstRead);
    }

    [Fact] void should_keep_both_origin_fences_until_after_the_last_append() => Received.InOrder(() =>
    {
        _ = _originLog.GetFromSequenceNumber((EventSequenceNumber)5, (EventSourceId)"order-1");
        _ = _secondOriginStorage.GetFromSequenceNumber((EventSequenceNumber)5, (EventSourceId)"order-3");
        _ = _originSequence.AppendMergeBatch(_fence.Token, Arg.Is<IEnumerable<EventToAppend>>(events => events.Any()), Arg.Any<IReadOnlyList<IdempotencyKey?>>(), Arg.Any<CorrelationId>(), Arg.Any<IEnumerable<Causation>>(), Arg.Any<Identity>(), Arg.Any<ConcurrencyScopes>());
        _ = _secondOrigin.AppendMergeBatch(_fence.Token, Arg.Is<IEnumerable<EventToAppend>>(events => events.Any()), Arg.Any<IReadOnlyList<IdempotencyKey?>>(), Arg.Any<CorrelationId>(), Arg.Any<IEnumerable<Causation>>(), Arg.Any<Identity>(), Arg.Any<ConcurrencyScopes>());
        _ = _originSequence.ReleaseMergeFence(_fence.Token);
        _ = _secondOrigin.ReleaseMergeFence(_fence.Token);
    });

    [Fact] void should_remove_storage_through_the_cleanup_grain_before_releasing_the_fence() => Received.InOrder(() =>
    {
        _ = _catalog.RecordMerge(_scope, 3, _fence.Token);
        _ = _storageCleanup.Remove(_scope);
        _ = _catalog.ReleaseMerge(_scope, _fence.Token);
    });

    long FirstFenceCall(IEventSequence sequence, params EventSourceId[] sources) => sequence.ReceivedCalls().First(call =>
        call.GetMethodInfo().Name == nameof(IEventSequence.FenceForMerge) &&
        call.GetArguments()[0] is Guid token && token == _fence.Token &&
        call.GetArguments()[1] is IReadOnlyCollection<EventSourceId> fencedSources && fencedSources.ToHashSet().SetEquals(sources)).GetSequenceNumber();
}
