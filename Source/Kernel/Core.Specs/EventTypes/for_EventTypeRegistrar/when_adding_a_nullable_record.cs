// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventTypes.for_EventTypeRegistrar;

public class when_adding_a_nullable_record : given.additive_evolution_enabled
{
    const string Incoming = """
        {
            "type": "object",
            "properties": {
                "name": { "type": "string" },
                "shippingAddress": { "$ref": "#/$defs/address" }
            },
            "$defs": {
                "address": {
                    "type": ["object", "null"],
                    "required": ["city"],
                    "properties": { "city": { "type": "string" } }
                }
            }
        }
        """;

    Task Because() => Register(Incoming);

    [Fact] void should_store_the_record_property_without_requiring_defaults_for_its_members() =>
        _definition.Generations.Single().Schema.Properties.ContainsKey("shippingAddress").ShouldBeTrue();
}
