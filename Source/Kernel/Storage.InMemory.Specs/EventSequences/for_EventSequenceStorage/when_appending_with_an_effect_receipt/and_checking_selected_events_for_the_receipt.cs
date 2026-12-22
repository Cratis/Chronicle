// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.Occurrences;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.InMemory.EventSequences.for_EventSequenceStorage.when_appending_with_an_effect_receipt;

public class and_checking_selected_events_for_the_receipt : given.a_receipt_storage
{
    async Task Establish() => await Recreate().AppendManyWithEffectReceipt([EventAt(1)], Receipt(1));

    [Theory]
    [InlineData("outbox", 1UL, true)]
    [InlineData("OUTBOX", 1UL, true)]
    [InlineData("outbox", 2UL, false)]
    [InlineData("other-sequence", 1UL, false)]
    public async Task should_match_only_the_receipt_sequence_and_range(string sequence, ulong slot, bool expected) =>
        (await Recreate().HasAppendedEffectReceiptCovering(new Dictionary<EventSequenceId, ulong[]> { [sequence] = [slot] })).ShouldEqual(expected);

    [Fact]
    public async Task should_find_the_receipt_through_another_sequence_in_the_namespace()
    {
        var @namespace = new EventStoreNamespaceStorage("store", "tenant", Substitute.For<Cratis.Choreography.Storage.IJobsStorage>(), Substitute.For<ISinks>());
        await ((IEffectReceiptStorage)@namespace.GetEventSequence(EventSequenceId.Outbox)).AppendManyWithEffectReceipt([EventAt(1)], Receipt(1));

        var log = (IEffectReceiptStorage)@namespace.GetEventSequence(EventSequenceId.Log);
        (await log.HasAppendedEffectReceiptCovering(new Dictionary<EventSequenceId, ulong[]> { [EventSequenceId.Outbox] = [1] })).ShouldBeTrue();
    }
}
