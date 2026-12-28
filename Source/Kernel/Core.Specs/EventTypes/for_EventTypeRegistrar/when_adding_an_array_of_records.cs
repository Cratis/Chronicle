// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventTypes.for_EventTypeRegistrar;

public class when_adding_an_array_of_records : given.additive_evolution_enabled
{
    const string Incoming = """
        {
            "type": "object",
            "required": ["lines"],
            "properties": {
                "name": { "type": "string" },
                "lines": {
                    "type": "array",
                    "items": {
                        "type": "object",
                        "required": ["product"],
                        "properties": { "product": { "type": "string" } }
                    }
                }
            }
        }
        """;

    Task Because() => Register(RegistrationWithDefaults(Incoming, ("/properties/lines", "[]")));

    [Fact] void should_store_the_default_for_the_array_without_requiring_one_for_its_record_members() =>
        _definition.Generations.Single().Schema.Node["properties"]!["lines"]!["default"]!.AsArray().ShouldBeEmpty();
}
