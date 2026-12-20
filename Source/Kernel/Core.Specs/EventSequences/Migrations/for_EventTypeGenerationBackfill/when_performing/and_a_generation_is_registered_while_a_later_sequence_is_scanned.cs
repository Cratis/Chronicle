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

    void Establish()
    {
        EventSequenceId laterId = "orders";
        _listedSequences = [laterId];
        _laterSequence = RegisterSequence(laterId);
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
    async Task should_scan_every_sequence_again()
    {
        await VerifyScansFromTheBeginning(2);
        await VerifyScansFromTheBeginning(2, _laterSequence);
    }
}
