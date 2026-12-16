// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.EventTypes;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_mirroring_production_into_a_rehearsal;

public class and_a_stored_generation_is_unregistered : given.an_event_sequence_in_a_live_rehearsal
{
    protected override void DescribeHistory()
    {
        _production.Add(EventAt(0UL));
        _production.Add(EventAt(1UL) with { GenerationalContent = new Dictionary<int, string> { [2] = """{"name":"stored-value"}""" } });
        _rehearsal.Add(EventAt(0UL, WatermarkedAt(0UL)));
        var converter = new ExpandoObjectConverter(new TypeFormats());
        _expandoObjectConverter.ToExpandoObject(Arg.Any<JsonObject>(), Arg.Any<JsonSchema>())
            .Returns(call => converter.ToExpandoObject(call.Arg<JsonObject>(), call.Arg<JsonSchema>()));
        _eventTypesStorage.GetFor(_eventType.Id, 2)
            .Returns(Task.FromException<EventTypeSchema>(new MissingEventSchemaForEventType(EventStore, _eventType.Id, 2)));
    }

    async Task Because() => await _eventSequence.MirrorOrigin();

    [Fact] void should_keep_the_unregistered_generation_s_content() =>
        ((IDictionary<string, object?>)_copies.Single().GenerationalContent[2])["name"].ShouldEqual("stored-value");
}
