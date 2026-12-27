// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.EventSequences.Migrations.for_EventTypeGenerationBackfill.when_performing;

[PerFactSpecificationLifecycle]
public class and_a_retry_pass_revisits_a_failed_event : given.a_backfill
{
    int _attempts;

    void Establish()
    {
        var withFourth = _definition with
        {
            Generations = [.. _definition.Generations, new EventTypeGenerationDefinition(4, _definition.Generations.Last().Schema)],
            Migrations = [.. _definition.Migrations, new EventTypeMigrationDefinition(3, 4, [], new JsonObject(), new JsonObject())]
        };
        _eventTypes.GetDefinition(TypeId).Returns(_definition, withFourth, withFourth);
        _migrationFailure = () => ++_attempts == 1 ? new InvalidOperationException() : null;
    }

    [Fact]
    public async Task should_succeed_if_the_event_can_be_migrated_on_the_next_pass()
    {
        await Perform();

        _result.TryGetError(out _).ShouldBeFalse();
    }

    [Fact]
    public async Task should_report_the_event_once_if_it_later_conflicts()
    {
        _writeResult = _ => false;

        await Perform();

        string.Join(" ", ErrorMessages).Split($"{EventSequenceId.Log}#0", StringSplitOptions.None).Length.ShouldEqual(2);
    }
}
