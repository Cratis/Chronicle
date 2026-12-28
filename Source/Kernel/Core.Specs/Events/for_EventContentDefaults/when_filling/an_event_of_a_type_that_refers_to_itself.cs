// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Events.for_EventContentDefaults.when_filling;

public class an_event_of_a_type_that_refers_to_itself : given.a_generation_with_added_defaults
{
    static readonly JsonSchema _schema = JsonSchema.FromJson("""
        {"type":"object",
         "properties":{"root":{"$ref":"#/definitions/Node"}},
         "definitions":{"Node":{"type":"object","properties":{
           "name":{"type":"string"},
           "next":{"oneOf":[{"type":"null"},{"$ref":"#/definitions/Node"}]},
           "children":{"type":"array","items":{"$ref":"#/definitions/Node"}}}}}}
        """);

    AppendedEvent _event;
    AppendedEvent _result;

    void Establish() => _event = EventWith("""{"root":{"name":"a","next":{"name":"b"},"children":[{"name":"c"}]}}""");

    void Because() => _result = _defaults.Fill(_event, _schema);

    [Fact] void should_return_the_event_as_it_was() => _result.ShouldBeSame(_event);
}
