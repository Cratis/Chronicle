// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Occurrences;

using StoredEffectReceipt = Cratis.Chronicle.Storage.Occurrences.EffectReceipt;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_with_an_effect_receipt;

public class and_sequence_numbers_keep_colliding : given.an_event_sequence_with_effect_receipts
{
    void Establish()
    {
        _collision = EffectReceiptWriteResult.DuplicateEventSequenceNumber;
        _eventSequenceStorage.GetTailSequenceNumber().Returns((EventSequenceNumber)43UL);
    }

    async Task Because() => _result = await AppendEffect();

    [Fact] void should_preserve_the_unsettled_outcome() => _result.Errors.ShouldContainOnly(AppendError.EffectReceiptUnsettled);
    [Fact] async Task should_attempt_exactly_the_cap() => await _receiptStorage.Received(EventSequence.MaxSequenceNumberCollisionAttempts).AppendManyWithEffectReceipt(Arg.Any<IEnumerable<EventToAppendToStorage>>(), Arg.Any<StoredEffectReceipt>());
}
