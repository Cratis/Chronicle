// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Events.for_EventContentDefaults.given;

public class a_generation_with_added_defaults : Specification
{
    protected static readonly EventType OrderPlaced = new(new EventTypeId("order-placed"), EventTypeGeneration.First);

    /* The generation as it is recorded once quantity, address.country, lines[].unit and the protected token were added in place. */
    protected static readonly JsonSchema Schema = JsonSchema.FromJson("""
        {"type":"object","properties":{
          "name":{"type":"string"},
          "quantity":{"type":["integer","null"],"default":42},
          "token":{"type":["string","null"],"default":"plain","security":[{"metadataType":"EncryptedSubject","details":""}]},
          "address":{"type":"object","properties":{
            "city":{"type":"string"},
            "country":{"type":["string","null"],"default":"NO"}}},
          "lines":{"type":"array","items":{"type":"object","properties":{
            "sku":{"type":"string"},
            "unit":{"type":["string","null"],"default":"each"}}}}
        }}
        """);

    protected EventContentDefaults _defaults;

    void Establish() => _defaults = new(new TypeFormats());

    protected static AppendedEvent EventWith(string json) =>
        new(EventContext.Empty with { EventType = OrderPlaced }, new ExpandoObjectConverter(new TypeFormats()).ToExpandoObject(JsonNode.Parse(json)!.AsObject(), Schema));

    protected static IDictionary<string, object?> Content(AppendedEvent @event) => @event.Content;

    protected static IDictionary<string, object?> Nested(object? value) => (ExpandoObject)value!;

    protected static IDictionary<string, object?> Line(AppendedEvent @event, int index) => (ExpandoObject)((IEnumerable<object?>)Content(@event)["lines"]!).ElementAt(index)!;
}
