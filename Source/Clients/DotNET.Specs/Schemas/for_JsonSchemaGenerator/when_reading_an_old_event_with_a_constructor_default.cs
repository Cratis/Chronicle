// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Contracts.Events;
using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.Schemas.for_JsonSchemaGenerator;

public class when_reading_an_old_event_with_a_constructor_default : given.a_json_schema_generator
{
    record OrderPlaced(string Number, int? Quantity = 42);

    [Fact]
    void should_record_the_default_the_client_reads_an_omission_as()
    {
        var schema = _generator.Generate(typeof(OrderPlaced));
        var client = JsonSerializer.Deserialize<OrderPlaced>("""{"Number":"A1"}""")!;

        var generation = new EventTypeGenerationDefinition();
        _generator.CollectEventPropertyDefaults(typeof(OrderPlaced), schema, generation, Substitute.For<IEventTypes>());

        JsonSerializer.Deserialize<int>(generation.PropertyDefaults["/properties/Quantity"]).ShouldEqual(client.Quantity!.Value);
    }
}
