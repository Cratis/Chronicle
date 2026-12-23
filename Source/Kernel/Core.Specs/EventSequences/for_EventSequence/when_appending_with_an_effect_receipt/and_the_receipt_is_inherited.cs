// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Occurrences;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.EventSequences.Branches;
using Cratis.Chronicle.Storage.Occurrences;
using EffectReceipt = Cratis.Chronicle.Occurrences.EffectReceipt;
using StoredEffectReceipt = Cratis.Chronicle.Storage.Occurrences.EffectReceipt;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_with_an_effect_receipt;

public class and_the_receipt_is_inherited : given.an_event_sequence
{
    readonly EffectReceipt _attempt = new("occurrence", "command", 2, "43");
    IEventSequenceStorage _origin;
    IEffectReceiptStorage _ownReceipts;
    AppendManyResult _replay;
    RecordEffectReceiptResult _receiptOnlyReplay;
    long _writesBefore;

    protected override Task<EventSequence> CreateEventSequence()
    {
        var own = Substitute.For<IEventSequenceStorage, IEffectReceiptStorage>();
        _ownReceipts = (IEffectReceiptStorage)own;
        _origin = Substitute.For<IEventSequenceStorage, IEffectReceiptStorage>();
        var receipt = new StoredEffectReceipt(
            OccurrenceIdentities.ForEffect(new(_attempt.OccurrenceId), _attempt.EffectKey),
            new(new(_attempt.OccurrenceId), 1),
            EffectOutcome.Appended,
            SequenceId,
            EventSequenceNumber.First,
            EventSequenceNumber.First,
            [],
            "42",
            DateTimeOffset.UnixEpoch);
        ((IEffectReceiptStorage)_origin).GetEffectReceipt(receipt.Id).Returns(receipt);
        var branch = new BranchEventSequenceStorage(own, _origin, () => Task.FromResult<EventSequenceNumber?>(EventSequenceNumber.First));
        _namespaceStorage.GetEventSequence(SequenceId).Returns(branch);
        return base.CreateEventSequence();
    }

    async Task Because()
    {
        _writesBefore = StateWrites;

        // The original result must be returned before inspecting even the retry's event list.
        var events = Enumerable.Repeat(0, 1).Select<int, EventToAppend>(_ => throw new given.SimulatedStateWriteError());
        _replay = await _eventSequence.AppendManyWithEffectReceipt(events, CorrelationId.New(), [], Identity.System, new(new Dictionary<EventSourceId, ConcurrencyScope>()), _attempt);
        _receiptOnlyReplay = await _eventSequence.RecordEffectReceipt(_attempt, EffectOutcome.NoEvents, []);
    }

    [Fact] void should_return_the_original_result() => (_replay.EffectAlreadyRecorded, _replay.EffectReceipt!.Response).ShouldEqual((true, "42"));

    [Fact] void should_return_the_original_result_for_a_receipt_only_retry() => (_receiptOnlyReplay.Status, _receiptOnlyReplay.Receipt.Response).ShouldEqual((EffectReceiptStatus.AlreadyRecorded, "42"));

    [Fact]
    async Task should_not_append_or_reconcile_the_inherited_effect()
    {
        await _ownReceipts.DidNotReceiveWithAnyArgs().AppendManyWithEffectReceipt(default!, default!);
        await _origin.DidNotReceiveWithAnyArgs().GetEventAt(default!);
        StateWrites.ShouldEqual(_writesBefore);
        _constraintIndexSequenceNumbers.ShouldBeEmpty();
    }
}
