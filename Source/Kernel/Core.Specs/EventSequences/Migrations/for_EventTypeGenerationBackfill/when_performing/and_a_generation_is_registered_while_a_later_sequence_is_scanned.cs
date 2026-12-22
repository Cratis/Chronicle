// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.EventSequences.Migrations.for_EventTypeGenerationBackfill.when_performing;

public class and_a_generation_is_registered_while_a_later_sequence_is_scanned : given.a_backfill
{
    IEventSequenceStorage _laterSequence;
    IEventSequenceStorage _newSequence;

    void Establish()
    {
        EventSequenceId laterId = "orders";
        EventSequenceId newId = "returns";
        _namespaceStorage.GetEventSequences().Returns([laterId], [laterId, newId]);
        _laterSequence = RegisterSequence(laterId);
        _newSequence = RegisterSequence(newId);
        var withFourth = _definition with
        {
            Generations = [.. _definition.Generations, new EventTypeGenerationDefinition(4, _definition.Generations.Last().Schema)],
            Migrations = [.. _definition.Migrations, new EventTypeMigrationDefinition(3, 4, [], new JsonObject(), new JsonObject())]
        };
        _laterSequence.TryAddGenerations(Arg.Any<StoredEventGenerations>(), Arg.Any<IEnumerable<GenerationToAdd>>()).Returns(_ =>
        {
            _definition = withFourth;
            return true;
        });
    }

    async Task Because() => await Perform();

    [Fact]
    async Task should_scan_existing_sequences_again()
    {
        await VerifyScansFromTheBeginning(2);
        await VerifyScansFromTheBeginning(2, _laterSequence);
    }

    [Fact]
    async Task should_backfill_the_new_sequence_on_the_rescan()
    {
        await VerifyScansFromTheBeginning(1, _newSequence);
        await _newSequence.Received(1).TryAddGenerations(
            _snapshot, Arg.Is<IEnumerable<GenerationToAdd>>(additions => additions.Any(addition => addition.Generation == 4)));
    }
}
