// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Storage.EventTypes;

namespace Cratis.Chronicle.Events.Constraints.for_ReindexConstraintsStep.when_performing;

public class and_a_governed_type_has_no_schema : for_ReindexConstraintsStep.given.a_handoff_reindex_step
{
    void Establish()
    {
        var @event = _events[1];
        var type = @event.Context.EventType with { Generation = 2 };
        _events[1] = @event with { Context = @event.Context with { EventType = type } };
        _eventTypes.GetFor(type.Id, type.Generation)
            .Returns(Task.FromException<EventTypeSchema>(new MissingEventSchemaForEventType("store", type.Id, type.Generation)));
    }

    async Task Because() => await Perform();

    [Fact] async Task should_index_the_claim_from_the_unchanged_content()
    {
        var value = new List<UniqueConstraintPropertyAndValue> { new("email", "last@example.com") }.GetValue();
        await _uniqueStorage.Received(1).Save(_events[1].Context.EventSourceId, _unique, 1, value, "");
    }

    [Fact] async Task should_report_progress_through_the_unregistered_generation() =>
        await _sequence.Received(1).ConstraintIndexRebuilt(_runId, Arg.Any<IEnumerable<ConstraintName>>(), new ConstraintIndexRebuildOutcome(true, 1));
}
