// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.EventSequences.Migrations.for_EventTypeGenerationBackfill.when_performing;

public class and_a_generation_is_registered_after_the_last_schema_check : given.a_backfill
{
    void Establish()
    {
        var withFourth = _definition with
        {
            Generations = [.. _definition.Generations, new EventTypeGenerationDefinition(4, _definition.Generations.Last().Schema)],
            Migrations = [.. _definition.Migrations, new EventTypeMigrationDefinition(3, 4, [], new JsonObject(), new JsonObject())]
        };
        _eventTypes.GetDefinition(TypeId).Returns(_definition, _definition, withFourth);
    }

    async Task Because() => await Perform();

    [Fact] async Task should_scan_the_events_twice() => await VerifyScansFromTheBeginning(2);
    [Fact] void should_add_the_new_generation() => _additions.ShouldContain(addition => addition.Generation == 4);
    [Fact] void should_close_the_scan_before_reading_the_new_generation() =>
        _calls.Take(5).ShouldEqual(["scan:False", "definition", "definition", "scan:True", "definition"]);
}
