// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Federation.for_FederationInbox;

public class when_the_producer_names_properties_another_way : Specification
{
    JsonObject _content = null!;

    void Establish()
    {
        _content = JsonNode.Parse("""{"Watchdog":"production","Status":"Healthy","Details":{"Reason":"ok"},"Items":[{"Name":"a"}],"extra":1}""")!.AsObject();
    }

    void Because()
    {
        var schema = JsonSchema.FromJson(
            """
            {
                "type": "object",
                "properties": {
                    "watchdog": { "type": "string" },
                    "status": { "type": "string" },
                    "details": { "type": "object", "properties": { "reason": { "type": "string" } } },
                    "items": { "type": "array", "items": { "type": "object", "properties": { "name": { "type": "string" } } } }
                }
            }
            """);
        FederatedContentCasing.Conform(_content, schema);
    }

    [Fact] void should_name_a_property_as_the_schema_does() => _content["watchdog"]!.GetValue<string>().ShouldEqual("production");
    [Fact] void should_not_keep_the_name_the_producer_used() => _content.ContainsKey("Watchdog").ShouldBeFalse();
    [Fact] void should_name_the_properties_of_a_nested_object() => _content["details"]!["reason"]!.GetValue<string>().ShouldEqual("ok");
    [Fact] void should_name_the_properties_of_the_items_of_an_array() => _content["items"]![0]!["name"]!.GetValue<string>().ShouldEqual("a");
    [Fact] void should_leave_a_property_the_schema_does_not_know() => _content["extra"]!.GetValue<int>().ShouldEqual(1);
}
