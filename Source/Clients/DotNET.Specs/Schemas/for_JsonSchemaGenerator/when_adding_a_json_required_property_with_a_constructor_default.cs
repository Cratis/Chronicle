// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Serialization;

namespace Cratis.Chronicle.Schemas.for_JsonSchemaGenerator;

public class when_adding_a_json_required_property_with_a_constructor_default : given.a_json_schema_generator
{
    record OriginalOrder(string Number);
    record OrderWithOptionalQuantity(string Number, int? Quantity = 42);
    record OrderWithRequiredQuantity(string Number, [property: JsonRequired] int? Quantity = 42);

    [Theory]
    [InlineData(typeof(OrderWithOptionalQuantity), SchemaEvolutionKind.Additive)]
    [InlineData(typeof(OrderWithRequiredQuantity), SchemaEvolutionKind.Breaking)]
    public void should_only_allow_the_addition_if_the_client_can_read_an_omission(Type evolvedType, SchemaEvolutionKind expected)
    {
        var stored = _generator.Generate(typeof(OriginalOrder));
        var incoming = _generator.Generate(evolvedType);

        SchemaEvolution.Classify(stored, incoming).ShouldEqual(expected);
    }
}
