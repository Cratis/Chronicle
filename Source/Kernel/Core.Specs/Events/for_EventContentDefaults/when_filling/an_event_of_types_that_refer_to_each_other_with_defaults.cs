// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Events.for_EventContentDefaults.when_filling;

public class an_event_of_types_that_refer_to_each_other_with_defaults : given.a_generation_with_added_defaults
{
    static readonly JsonSchema _schema = JsonSchema.FromJson("""
        {"type":"object",
         "properties":{"order":{"$ref":"#/definitions/Order"}},
         "definitions":{
           "Order":{"type":"object","properties":{
             "status":{"type":"string","default":"open"},
             "lines":{"type":"array","items":{"$ref":"#/definitions/Line"}}}},
           "Line":{"type":"object","properties":{
             "unit":{"type":"string","default":"each"},
             "order":{"$ref":"#/definitions/Order"}}}}}
        """);

    AppendedEvent _event;
    AppendedEvent _result;
    IDictionary<string, object?> _order;
    IDictionary<string, object?> _line;

    void Establish() => _event = EventWith("{}") with
    {
        Content = new ExpandoObjectConverter(new TypeFormats()).ToExpandoObject(
            JsonNode.Parse("""{"order":{"lines":[{"order":{"lines":[]}}]}}""")!.AsObject(),
            _schema)
    };

    void Because()
    {
        _result = _defaults.Fill(_event, _schema);
        _order = Nested(Content(_result)["order"]);
        _line = Nested(((IEnumerable<object?>)_order["lines"]!).First());
    }

    [Fact] void should_fill_the_first_type() => _order["status"].ShouldEqual("open");
    [Fact] void should_fill_the_type_it_refers_to() => _line["unit"].ShouldEqual("each");
    [Fact] void should_leave_the_repeated_type_as_stored() => Nested(_line["order"]).ContainsKey("status").ShouldBeFalse();
}
