// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Storage.MongoDB.EventSequences.for_EventSequenceStorage.when_appending_with_an_effect_receipt;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class and_checking_selected_events_for_the_receipt(ReplicaSetMongoDBFixture fixture) : given.a_receipt_storage(fixture)
{
    async Task Establish() => await Recreate().AppendManyWithEffectReceipt([EventAt(1)], Receipt(1));

    [Theory]
    [InlineData("event-log", 1UL, true)]
    [InlineData("EVENT-LOG", 1UL, true)]
    [InlineData("event-log", 2UL, false)]
    [InlineData("other-sequence", 1UL, false)]
    public async Task should_match_only_the_receipt_sequence_and_range(string sequence, ulong slot, bool expected) =>
        (await Recreate().HasAppendedEffectReceiptCovering(new Dictionary<EventSequenceId, ulong[]> { [sequence] = [slot] })).ShouldEqual(expected);
}
