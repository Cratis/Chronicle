// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Events.for_EventContentDefaults.when_filling;

public class an_event_of_types_that_double_at_every_level : given.types_that_double_at_every_level
{
    static readonly JsonSchema _schema = SchemaWithReference("""{}""");

    AppendedEvent _event;
    IDictionary<string, object?> _deepest;

    void Establish()
    {
        var content = new JsonObject();
        for (var level = 0; level < Levels; level++)
        {
            content = new JsonObject { [level % 2 == 0 ? "left" : "right"] = content };
        }

        _event = EventWith("{}") with
        {
            Content = new ExpandoObjectConverter(new TypeFormats()).ToExpandoObject(new JsonObject { ["first"] = content }, _schema)
        };
    }

    void Because()
    {
        _deepest = Nested(Content(_defaults.Fill(_event, _schema))["first"]);
        for (var level = Levels - 1; level >= 0; level--)
        {
            _deepest = Nested(_deepest[level % 2 == 0 ? "left" : "right"]);
        }
    }

    [Fact] void should_fill_the_last_type() => _deepest["unit"].ShouldEqual("each");
}
