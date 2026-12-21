// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.EventSequences.Migrations.for_EventTypeGenerationBackfill.when_performing;

public class and_the_namespace_has_an_inbox_and_a_custom_sequence : given.a_backfill
{
    IEventSequenceStorage _inbox;
    IEventSequenceStorage _customSequence;

    void Establish()
    {
        EventSequenceId inboxId = EventSequenceId.InboxPrefix + "upstream";
        EventSequenceId customId = "orders";
        _listedSequences = [inboxId, customId];
        _inbox = RegisterSequence(inboxId);
        _customSequence = RegisterSequence(customId);
    }

    async Task Because() => await Perform();

    [Fact] async Task should_add_missing_generations_in_the_event_log() => await VerifyAddedMissingGenerations(_sequence);
    [Fact] async Task should_add_missing_generations_in_the_inbox() => await VerifyAddedMissingGenerations(_inbox);
    [Fact] async Task should_add_missing_generations_in_the_custom_sequence() => await VerifyAddedMissingGenerations(_customSequence);

    Task VerifyAddedMissingGenerations(IEventSequenceStorage sequence) => sequence.Received(1).TryAddGenerations(
        _snapshot, Arg.Is<IEnumerable<GenerationToAdd>>(additions => additions.Single().Generation == 3));
}
