// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Events.for_EventCompliance.when_releasing;

public class an_event_with_a_default_classified_in_a_later_generation : given.a_stored_generation_with_inherited_protection
{
    AppendedEvent _stored;
    AppendedEvent _result;

    void Establish()
    {
        _own = JsonSchema.FromJson("""
            {"type":"object","properties":{
              "name":{"type":"string","default":"example"},
              "quantity":{"type":"integer","default":42}
            }}
            """);
        _definition = _definition with { Generations = [new(1, _own), new(2, _classified)] };
        _stored = EventWith(new JsonObject()) with { GenerationalContent = new Dictionary<int, string> { [1] = "{}" } };
    }

    async Task Because() => _result = (await _compliance.ReleaseStrict([_stored], new Dictionary<EventType, EventTypeSchema>
    {
        [_type] = new(_type, EventTypeOwner.Client, EventTypeSource.Code, _own)
    })).Single();

    [Fact] void should_not_fill_the_classified_property_in_current_content() => ((IDictionary<string, object?>)_result.Content).ContainsKey("name").ShouldBeFalse();
    [Fact] void should_not_fill_the_classified_property_in_history() => JsonNode.Parse(_result.GenerationalContent[1])!.AsObject().ContainsKey("name").ShouldBeFalse();
    [Fact] void should_fill_the_unclassified_property_in_current_content() => ((IDictionary<string, object?>)_result.Content)["quantity"].ShouldEqual(42);
    [Fact] void should_fill_the_unclassified_property_in_history() => JsonNode.Parse(_result.GenerationalContent[1])!["quantity"]!.GetValue<int>().ShouldEqual(42);
}
