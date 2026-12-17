// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;

namespace Cratis.Chronicle.Events.for_EventContentDefaults.when_filling;

public class the_generational_content_of_an_event : given.a_generation_with_added_defaults
{
    AppendedEvent _result;

    void Because() => _result = _defaults.FillGenerations(
        EventWith("""{"name":"order"}""") with
        {
            GenerationalContent = new Dictionary<int, string> { [1] = """{"name":"order","quantity":null,"address":{"city":"Oslo"},"lines":[{"sku":"a"}]}""" }
        },
        new Dictionary<EventType, EventTypeSchema> { [OrderPlaced] = new(OrderPlaced, EventTypeOwner.Client, EventTypeSource.Code, Schema) });

    JsonObject Generation => JsonNode.Parse(_result.GenerationalContent[1])!.AsObject();

    [Fact] void should_keep_the_explicit_null() => (Generation.TryGetPropertyValue("quantity", out var quantity) && quantity is null).ShouldBeTrue();
    [Fact] void should_fill_the_nested_default() => Generation["address"]!["country"]!.GetValue<string>().ShouldEqual("NO");
    [Fact] void should_fill_the_default_of_an_array_item() => Generation["lines"]![0]!["unit"]!.GetValue<string>().ShouldEqual("each");
    [Fact] void should_not_fill_a_protected_property() => Generation.ContainsKey("token").ShouldBeFalse();
}
