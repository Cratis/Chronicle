// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Schemas;


namespace Cratis.Chronicle.EventTypes.for_EventTypeRegistrar;

public class when_adding_a_property_to_array_items : given.additive_evolution_enabled
{
    const string Previous = """{"type":"object","properties":{"lines":{"type":"array","items":{"type":"object","properties":{"product":{"type":"string"}}}}}}""";
    const string Incoming = """{"type":"object","properties":{"lines":{"type":"array","items":{"type":"object","required":["unit"],"properties":{"product":{"type":"string"},"unit":{"type":"string"}}}}}}""";

    void Establish() => _definition = StoredEventType("some-event", (1, Previous));

    Task Because() => Register(RegistrationWithDefaults(Incoming, ("/properties/lines/items/properties/unit", "\"piece\"")));

    [Fact] void should_record_the_default_for_each_item() =>
        _definition.Generations.Single().Schema.Node["properties"]!["lines"]!["items"]!["properties"]!["unit"]!["default"]!.GetValue<string>().ShouldEqual("piece");

    [Fact] void should_still_accept_old_item_shapes_on_append() =>
        _definition.Generations.Single().Schema.Validate("""{"lines":[{"product":"hammer"}]}""").ShouldBeEmpty();
}
