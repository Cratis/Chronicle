// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.EventSequences.Migrations.for_EventTypeGenerationBackfill.when_performing;

public class and_the_write_conflicts_and_succeeds_on_a_later_pass : given.a_backfill
{
    void Establish()
    {
        var withFourth = _definition with
        {
            Generations = [.. _definition.Generations, new EventTypeGenerationDefinition(4, _definition.Generations.Last().Schema)],
            Migrations = [.. _definition.Migrations, new EventTypeMigrationDefinition(3, 4, [], new JsonObject(), new JsonObject())]
        };
        _writeResult = _ => _writes.Count > 2;
        _eventTypes.GetDefinition(TypeId).Returns(_definition, withFourth);
    }

    async Task Because() => await Perform();

    [Fact] void should_report_success() => _result.TryGetError(out _).ShouldBeFalse();
}
