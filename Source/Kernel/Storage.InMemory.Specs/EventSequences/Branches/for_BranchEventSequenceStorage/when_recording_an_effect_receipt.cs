// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.EventSequences.Branches;
using Cratis.Chronicle.Storage.Namespaces;
using Cratis.Chronicle.Storage.Occurrences;

namespace Cratis.Chronicle.Storage.InMemory.EventSequences.Branches.for_BranchEventSequenceStorage;

[PerFactSpecificationLifecycle] // Each write-path case starts with its own empty receipt store.
public class when_recording_an_effect_receipt : given.a_branch_of_an_event_log
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_find_the_receipt_only_in_the_branch(bool fenced)
    {
        var receipt = new EffectReceipt("effect:branch", new(new("occurrence"), 1), EffectOutcome.NoEvents, null, null, null, [], "42", DateTimeOffset.UnixEpoch);
        var occurrenceId = receipt.Lease.OccurrenceId;
        var commit = new NamespaceCommitContext(NamespaceIncarnationId.New(), CancellationToken.None);
        var branch = fenced ? WithWriterFence(commit) : _branch;
        var receipts = (IEffectReceiptStorage)branch;

        var result = branch is INamespaceFencedEventSequenceStorage writer
            ? await writer.AppendManyWithEffectReceipt(commit, [], receipt)
            : await receipts.AppendManyWithEffectReceipt([], receipt);

        result.ShouldEqual(EffectReceiptWriteResult.Written);
        (await receipts.GetEffectReceipt(receipt.Id))!.Response.ShouldEqual(receipt.Response);
        (await receipts.GetEffectReceipts(occurrenceId)).Single().Id.ShouldEqual(receipt.Id);
        (await receipts.GetEffectReceiptsForOccurrences([occurrenceId])).Single().Id.ShouldEqual(receipt.Id);
        (await _origin.GetEffectReceipt(receipt.Id)).ShouldBeNull();
    }

    [Fact]
    public async Task should_report_when_the_provider_does_not_support_receipts()
    {
        var own = Substitute.For<IEventSequenceStorage>();
        var branch = new BranchEventSequenceStorage(own, _origin, () => Task.FromResult<EventSequenceNumber?>(_forkPoint));

        var error = await Catch.Exception(() => branch.GetEffectReceipt("effect:unsupported"));

        error.ShouldBeOfExactType<OccurrencesStorageNotSupported>();
    }

    BranchEventSequenceStorage WithWriterFence(NamespaceCommitContext commit)
    {
        var own = Substitute.For<IEventSequenceStorage, IEffectReceiptStorage, INamespaceFencedEventSequenceStorage>();
        var receipts = (IEffectReceiptStorage)own;
        receipts.GetEffectReceipt(Arg.Any<string>()).Returns(call => _own.GetEffectReceipt(call.Arg<string>()));
        receipts.GetEffectReceipts(Arg.Any<OccurrenceId>()).Returns(call => _own.GetEffectReceipts(call.Arg<OccurrenceId>()));
        receipts.GetEffectReceiptsForOccurrences(Arg.Any<IEnumerable<OccurrenceId>>()).Returns(call => _own.GetEffectReceiptsForOccurrences(call.Arg<IEnumerable<OccurrenceId>>()));
        ((INamespaceFencedEventSequenceStorage)own).AppendManyWithEffectReceipt(commit, Arg.Any<IEnumerable<EventToAppendToStorage>>(), Arg.Any<EffectReceipt>())
            .Returns(call => _own.AppendManyWithEffectReceipt(call.Arg<IEnumerable<EventToAppendToStorage>>(), call.Arg<EffectReceipt>()));

        return new FencedBranchEventSequenceStorage(own, _origin, () => Task.FromResult<EventSequenceNumber?>(_forkPoint));
    }
}
