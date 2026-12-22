// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Events.for_EventContentDefaults.when_filling;

public class an_event_missing_structured_values_twice : given.a_generation_with_added_defaults
{
    static readonly JsonSchema _schema = JsonSchema.FromJson("""
        {"type":"object","properties":{
          "address":{"type":"object","default":{},"properties":{"country":{"type":"string","default":"NO"}}},
          "lines":{"type":"array","default":[{}],"items":{"type":"object","properties":{"unit":{"type":"string","default":"each"}}}}
        }}
        """);

    AppendedEvent _filled;
    AppendedEvent _result;

    void Establish() => _filled = _defaults.Fill(EventWith("{}"), _schema);

    void Because() => _result = _defaults.Fill(_filled, _schema);

    [Fact] void should_fill_children_of_a_default_object_on_the_first_pass() => Nested(Content(_filled)["address"])["country"].ShouldEqual("NO");
    [Fact] void should_fill_children_of_a_default_array_on_the_first_pass() => Line(_filled, 0)["unit"].ShouldEqual("each");
    [Fact] void should_not_change_the_content_on_the_second_pass() => _result.ShouldBeSame(_filled);
}
