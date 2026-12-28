// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Events.for_EventContentDefaults.when_filling;

public class an_event_with_a_recursive_default_twice : given.a_generation_with_added_defaults
{
    static readonly JsonSchema _schema = JsonSchema.FromJson("""
        {"type":"object",
         "properties":{"root":{"$ref":"#/definitions/Node","default":{}}},
         "definitions":{"Node":{"type":"object","properties":{
           "name":{"type":"string","default":"none"},
           "next":{"$ref":"#/definitions/Node","default":{}}}}}}
        """);

    AppendedEvent _first;
    AppendedEvent _second;
    IDictionary<string, object?> _root;

    void Because()
    {
        _first = _defaults.Fill(EventWith("{}"), _schema);
        _second = _defaults.Fill(_first, _schema);
        _root = Nested(Content(_first)["root"]);
    }

    [Fact] void should_fill_the_created_object() => _root["name"].ShouldEqual("none");
    [Fact] void should_stop_at_the_repeated_type() => Nested(_root["next"]).ShouldBeEmpty();
    [Fact] void should_change_nothing_the_second_time() => _second.ShouldBeSame(_first);
}
