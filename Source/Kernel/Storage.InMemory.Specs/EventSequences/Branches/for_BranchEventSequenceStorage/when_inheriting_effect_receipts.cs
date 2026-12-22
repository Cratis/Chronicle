// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.EventSequences.Branches;
using Cratis.Chronicle.Storage.Namespaces;
using Cratis.Chronicle.Storage.Occurrences;

namespace Cratis.Chronicle.Storage.InMemory.EventSequences.Branches.for_BranchEventSequenceStorage;

[PerFactSpecificationLifecycle] // Each case sets up different origin receipt and fork data.
public class when_inheriting_effect_receipts : given.a_branch_of_an_event_log
{
    const string ReceiptId = "effect";
    static readonly OccurrenceId _occurrence = "occurrence";
    IEventSequenceStorage _parent;

    void Establish() => _parent = Substitute.For<IEventSequenceStorage, IEffectReceiptStorage>();

    [Theory]
    [InlineData(EffectOutcome.Appended, 0UL, ForkPoint, true, true)]
    [InlineData(EffectOutcome.Appended, ForkPoint, ForkPoint + 1, true, false)]
    [InlineData(EffectOutcome.Appended, ForkPoint + 1, ForkPoint + 1, true, false)]
    [InlineData(EffectOutcome.Appended, 0UL, ForkPoint, false, false)]
    [InlineData(EffectOutcome.NoEvents, 0UL, 0UL, true, false)]
    [InlineData(EffectOutcome.Refused, 0UL, 0UL, true, false)]
    public async Task should_inherit_only_the_entire_appended_range_of_the_forked_sequence(
        EffectOutcome outcome, ulong first, ulong last, bool isLog, bool inherited)
    {
        var originReceipt = Receipt(outcome, isLog ? EventSequenceId.Log : "other", first, last);
        ((IEffectReceiptStorage)_parent).GetEffectReceipt(ReceiptId).Returns(originReceipt);
        var branch = new BranchEventSequenceStorage(_own, _parent, () => Task.FromResult(_forkPoint));

        (await branch.GetEffectReceipt(ReceiptId) is not null).ShouldEqual(inherited);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_replay_the_inherited_result_without_writing_or_listing_it(bool fenced)
    {
        var winning = Receipt(EffectOutcome.Appended, EventSequenceId.Log, ForkPoint, ForkPoint);
        var parentReceipts = (IEffectReceiptStorage)_parent;
        parentReceipts.GetEffectReceipt(ReceiptId).Returns(winning);
        parentReceipts.GetEffectReceipts(_occurrence).Returns(Task.FromResult<IEnumerable<EffectReceipt>>([winning]));
        parentReceipts.GetEffectReceiptsForOccurrences(Arg.Any<IEnumerable<OccurrenceId>>()).Returns(Task.FromResult<IEnumerable<EffectReceipt>>([winning]));
        parentReceipts.HasAppendedEffectReceiptCovering(Arg.Any<IReadOnlyDictionary<EventSequenceId, ulong[]>>()).Returns(true);
        var commit = new NamespaceCommitContext(NamespaceIncarnationId.New(), CancellationToken.None);
        var own = Substitute.For<IEventSequenceStorage, IEffectReceiptStorage, INamespaceFencedEventSequenceStorage>();
        var receipts = (IEffectReceiptStorage)own;
        var fencedOwn = (INamespaceFencedEventSequenceStorage)own;
        var branch = fenced
            ? new FencedBranchEventSequenceStorage(own, _parent, () => Task.FromResult(_forkPoint))
            : new BranchEventSequenceStorage(own, _parent, () => Task.FromResult(_forkPoint));
        var attempted = Receipt(EffectOutcome.NoEvents) with { Response = "43" };

        var result = branch is FencedBranchEventSequenceStorage writer
            ? await writer.AppendManyWithEffectReceipt(commit, [], attempted)
            : await branch.AppendManyWithEffectReceipt([], attempted);
        var receipt = branch is FencedBranchEventSequenceStorage reader
            ? await reader.GetEffectReceipt(commit, ReceiptId)
            : await branch.GetEffectReceipt(ReceiptId);

        result.ShouldEqual(EffectReceiptWriteResult.AlreadyRecorded);
        receipt!.ShouldEqual(winning);
        (await branch.GetEffectReceipts(_occurrence)).ShouldBeEmpty();
        (await branch.GetEffectReceiptsForOccurrences([_occurrence])).ShouldBeEmpty();
        (await branch.HasAppendedEffectReceiptCovering(new Dictionary<EventSequenceId, ulong[]> { [EventSequenceId.Log] = [ForkPoint] })).ShouldBeFalse();
        await parentReceipts.DidNotReceiveWithAnyArgs().AppendManyWithEffectReceipt(default!, default!);
        await receipts.DidNotReceiveWithAnyArgs().AppendManyWithEffectReceipt(default!, default!);
        await fencedOwn.DidNotReceiveWithAnyArgs().AppendManyWithEffectReceipt(default!, default!, default!);
        if (fenced) await fencedOwn.Received().GetEffectReceipt(commit, ReceiptId);
    }

    [Fact]
    public async Task should_prefer_a_rehearsals_own_receipt_when_it_appears_while_fixing_the_fork()
    {
        var originReceipt = Receipt(EffectOutcome.Appended, EventSequenceId.Log, ForkPoint, ForkPoint);
        ((IEffectReceiptStorage)_parent).GetEffectReceipt(ReceiptId).Returns(originReceipt);
        var ownReceipt = Receipt(EffectOutcome.NoEvents) with { Response = "43" };
        var rehearsal = new BranchEventSequenceStorage(_own, new MirroredEventSequenceStorage(_parent), RecordOwnThenGetFork, rememberForkPoint: false);

        (await rehearsal.GetEffectReceipt(ReceiptId))!.Response.ShouldEqual(ownReceipt.Response);
        (await rehearsal.GetEffectReceiptsForOccurrences([_occurrence])).Single().Response.ShouldEqual(ownReceipt.Response);

        // Another writer records locally after the lookup's first own-receipt read, before it sees the fixed fork.
        async Task<EventSequenceNumber?> RecordOwnThenGetFork()
        {
            (await _own.AppendManyWithEffectReceipt([], ownReceipt)).ShouldEqual(EffectReceiptWriteResult.Written);
            return ForkPoint;
        }
    }

    [Fact]
    public async Task should_inherit_only_receipts_visible_through_the_rehearsals_fork()
    {
        var originReceipt = Receipt(EffectOutcome.Appended, EventSequenceId.Log, ForkPoint, ForkPoint);
        ((IEffectReceiptStorage)_parent).GetEffectReceipt(ReceiptId).Returns(originReceipt);
        var rehearsal = new BranchEventSequenceStorage(_own, new MirroredEventSequenceStorage(_parent), () => Task.FromResult(_forkPoint), rememberForkPoint: false);
        var branch = new BranchEventSequenceStorage(_origin, rehearsal, () => Task.FromResult<EventSequenceNumber?>(new(ForkPoint + 1)));
        _forkPoint = null;
        (await branch.GetEffectReceipt(ReceiptId)).ShouldBeNull();
        _forkPoint = ForkPoint;

        (await branch.GetEffectReceipt(ReceiptId))!.ShouldEqual(originReceipt);
    }

    [Fact]
    public async Task should_inherit_past_a_rehearsals_own_receipt_that_cannot_be_inherited()
    {
        var originReceipt = Receipt(EffectOutcome.Appended, EventSequenceId.Log, ForkPoint, ForkPoint);
        ((IEffectReceiptStorage)_parent).GetEffectReceipt(ReceiptId).Returns(originReceipt);
        (await _own.AppendManyWithEffectReceipt([], Receipt(EffectOutcome.NoEvents))).ShouldEqual(EffectReceiptWriteResult.Written);
        var rehearsal = new BranchEventSequenceStorage(_own, new MirroredEventSequenceStorage(_parent), () => Task.FromResult<EventSequenceNumber?>(ForkPoint), rememberForkPoint: false);
        var branch = new BranchEventSequenceStorage(_origin, rehearsal, () => Task.FromResult<EventSequenceNumber?>(new(ForkPoint + 1)));

        (await branch.GetEffectReceipt(ReceiptId))!.ShouldEqual(originReceipt);
    }

    [Fact]
    public async Task should_not_read_the_origin_when_the_namespace_fence_refuses()
    {
        var commit = new NamespaceCommitContext(NamespaceIncarnationId.New(), CancellationToken.None);
        var own = Substitute.For<IEventSequenceStorage, IEffectReceiptStorage, INamespaceFencedEventSequenceStorage>();
        var refusal = new InvalidOperationException("The namespace was removed.");
        ((INamespaceFencedEventSequenceStorage)own).GetEffectReceipt(commit, ReceiptId).Returns(Task.FromException<EffectReceipt?>(refusal));
        var branch = new FencedBranchEventSequenceStorage(own, _parent, () => Task.FromResult<EventSequenceNumber?>(ForkPoint));

        (await Catch.Exception(() => branch.GetEffectReceipt(commit, ReceiptId))).ShouldEqual(refusal);
        await ((IEffectReceiptStorage)_parent).DidNotReceiveWithAnyArgs().GetEffectReceipt(default!);
    }

    static EffectReceipt Receipt(EffectOutcome outcome, EventSequenceId? sequence = null, ulong first = 0, ulong last = 0) => new(
        ReceiptId,
        new(_occurrence, 1),
        outcome,
        outcome == EffectOutcome.Appended ? sequence : null,
        outcome == EffectOutcome.Appended ? new(first) : null,
        outcome == EffectOutcome.Appended ? new(last) : null,
        [],
        "42",
        DateTimeOffset.UnixEpoch);
}
