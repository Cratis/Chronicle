// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Json;

namespace Cratis.Chronicle.Schemas.for_JsonSchemaGenerator;

public class when_reading_an_old_event_with_a_constructor_default : given.a_json_schema_generator
{
    record OrderPlaced(string Number, int? Quantity = 42)
    {
        public string? Source { get; init; } = "website";
    }

    [Theory]
    [InlineData("""{"Number":"A1"}""", 42)]
    [InlineData("""{"Number":"A2","Quantity":3}""", 3)]
    [InlineData("""{"Number":"A3","Quantity":null}""", null)]
    public void should_read_the_same_quantity_in_the_client_and_kernel(string payload, int? expected)
    {
        var schema = _generator.Generate(typeof(OrderPlaced));
        var client = JsonSerializer.Deserialize<OrderPlaced>(payload)!;
        var converter = new ExpandoObjectConverter(_typeFormats);
        var kernel = (IDictionary<string, object?>)converter.ToExpandoObject(JsonNode.Parse(payload)!.AsObject(), schema);

        client.Quantity.ShouldEqual(expected);
        kernel.TryGetValue(nameof(OrderPlaced.Quantity), out var quantity);
        quantity.ShouldEqual(client.Quantity);
        kernel.ContainsKey(nameof(OrderPlaced.Source)).ShouldBeFalse();
    }
}
