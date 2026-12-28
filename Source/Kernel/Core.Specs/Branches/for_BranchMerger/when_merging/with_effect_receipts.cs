// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Occurrences;

namespace Cratis.Chronicle.Branches.for_BranchMerger.when_merging;

[PerFactSpecificationLifecycle] // Each case makes a different merge decision.
public class with_effect_receipts : given.a_branch_merger
{
    IEffectReceiptStorage _receipts;

    void Establish()
    {
        var sourceLog = Substitute.For<IEventSequenceStorage, IEffectReceiptStorage>();
        _receipts = (IEffectReceiptStorage)sourceLog;
        sourceLog.GetFromSequenceNumber(Arg.Any<EventSequenceNumber>()).Returns(_ => CursorOver(_rehearsalEvents));
        _source.GetEventSequence(EventSequenceId.Log).Returns(sourceLog);
        _rehearsalEvents.Add(EventFor("order-1", 0, Watermark(4)));
        _rehearsalEvents.Add(EventFor("order-2", 1, Watermark(4)));
        _rehearsalEvents.Add(EventFor("order-3", 2, Watermark(4)));
    }

    [Theory]
    [InlineData(EffectOutcome.Appended, false, true)]
    [InlineData(EffectOutcome.Appended, true, false)]
    [InlineData(EffectOutcome.NoEvents, false, false)]
    [InlineData(EffectOutcome.Refused, false, false)]
    public async Task should_refuse_only_if_the_selection_includes_an_event_covered_by_an_appended_receipt(EffectOutcome outcome, bool selective, bool refuses)
    {
        EventSequenceNumber? slot = outcome == EffectOutcome.Appended ? new(1) : null;
        var receipt = new EffectReceipt("effect", new("occurrence", 1), outcome, slot is null ? null : EventSequenceId.Log, slot, slot, [], null, _now);
        _receipts.HasAppendedEffectReceiptCovering(Arg.Any<IReadOnlyDictionary<EventSequenceId, ulong[]>>()).Returns(call =>
            receipt.CoversAny(call.Arg<IReadOnlyDictionary<EventSequenceId, ulong[]>>()));

        if (refuses)
        {
            await ShouldRefuse([]);
        }
        else
        {
            var merged = await _merger.Merge(EventStore, _scope, selective ? [new(0), new(2)] : []);

            merged.ShouldEqual(selective ? 2 : 3);
            _appended.SelectMany(batch => batch).Count().ShouldEqual(merged);
        }
    }

    [Fact]
    public async Task should_refuse_if_the_provider_cannot_check_coverage()
    {
        _receipts.HasAppendedEffectReceiptCovering(Arg.Any<IReadOnlyDictionary<EventSequenceId, ulong[]>>())
            .Returns(_ => Task.FromException<bool>(new OccurrencesStorageNotSupported()));

        await ShouldRefuse([]);
    }

    async Task ShouldRefuse(EventSequenceNumber[] selection)
    {
        var error = await Catch.Exception(() => _merger.Merge(EventStore, _scope, selection));

        error.ShouldBeOfExactType<BranchMergeWouldDropEffectReceipts>();
        _appended.ShouldBeEmpty();
        await _originSequence.DidNotReceive().FenceForMerge(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<EventSourceId>>());
        await _storageCleanup.DidNotReceive().Remove(_scope);
        await _catalog.Received(1).ReleaseMerge(_scope, _fence.Token);
    }
}
