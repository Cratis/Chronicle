// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.Occurrences;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.when_using_a_namespace_fence;

public class and_checking_selected_events_for_effect_receipts : given.a_fenced_storage
{
    async Task Establish()
    {
        // Write through the fenced API, then query outside that transaction as the merger does.
        var result = await _fenced.AppendManyWithEffectReceipt(
            _context,
            [_event with { SequenceNumber = 1 }, _event with { SequenceNumber = 2 }],
            Receipt(1) with { LastSequenceNumber = 2 });
        result.ShouldEqual(EffectReceiptWriteResult.Written);
    }

    [Theory]
    [InlineData(true, 1UL, true)]
    [InlineData(true, 2UL, true)]
    [InlineData(true, 3UL, false)]
    [InlineData(false, 1UL, false)]
    public async Task should_match_only_the_receipt_sequence_and_range(bool sameSequence, ulong slot, bool expected)
    {
        var selected = new Dictionary<EventSequenceId, ulong[]> { [sameSequence ? _eventSequenceId : new("other-sequence")] = [0, slot] };

        (await Recreate().HasAppendedEffectReceiptCovering(selected)).ShouldEqual(expected);
    }

    [Fact]
    public async Task should_find_the_receipt_through_another_sequence()
    {
        IEffectReceiptStorage another = RecreateStorage(new EventSequenceId("another-sequence"));

        (await another.HasAppendedEffectReceiptCovering(new Dictionary<EventSequenceId, ulong[]> { [_eventSequenceId] = [1] })).ShouldBeTrue();
    }
}
