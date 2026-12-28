// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventTypes.for_EventTypeRegistrar;

public class when_a_protected_nullable_property_has_a_null_default : given.additive_evolution_enabled
{
    const string Incoming = """
        {
            "type": "object",
            "properties": {
                "name": { "type": "string" },
                "customerAge": { "type": ["integer", "null"], "compliance": [{ "metadataType": "PII" }] }
            }
        }
        """;

    Task Because() => Register(RegistrationWithDefaults(Incoming, ("/properties/customerAge", "null")));

    [Fact] void should_store_the_property_without_a_default() =>
        _definition.Generations.Single().Schema.Properties["customerAge"].Node.ContainsKey("default").ShouldBeFalse();
}
