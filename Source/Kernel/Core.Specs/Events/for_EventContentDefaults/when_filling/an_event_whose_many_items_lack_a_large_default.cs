// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Events.for_EventContentDefaults.when_filling;

public class an_event_whose_many_items_lack_a_large_default : given.a_generation_with_added_defaults
{
    /* A thousand items that each lack a list of a thousand numbers would create a million values. */
    static readonly JsonSchema _schema = JsonSchema.FromJson($$$"""
        {"type":"object","properties":{
          "lines":{"type":"array","items":{"type":"object","properties":{
            "numbers":{"type":"array","items":{"type":"integer"},"default":[{{{string.Join(',', Enumerable.Range(0, 1_000))}}}]} } } } } }
        """);
    static readonly Dictionary<EventType, EventTypeSchema> _schemas = new() { [OrderPlaced] = new(OrderPlaced, EventTypeOwner.Client, EventTypeSource.Code, _schema) };

    AppendedEvent _event;
    AppendedEvent _result;
    AppendedEvent _generationalResult;

    void Establish()
    {
        const string line = """{"sku":"a"}""";
        var json = $$"""{"lines":[{{string.Join(',', Enumerable.Repeat(line, 1_000))}}]}""";
        _event = EventWith(json) with { GenerationalContent = new Dictionary<int, string> { [1] = json } };
    }

    void Because()
    {
        _result = _defaults.Fill(_event, _schema);
        _generationalResult = _defaults.FillGenerations(_event, _schemas);
    }

    [Fact] void should_leave_the_event_as_stored() => _result.ShouldBeSame(_event);
    [Fact] void should_leave_the_generational_content_as_stored() => _generationalResult.ShouldBeSame(_event);
}
