// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Projections.for_Projection.when_folding_initial_values;

public class and_the_read_model_has_both_Id_and_id_properties : given.a_projection_with_initial_values
{
    void Establish()
    {
        var schema = _model.Schemas[ReadModelGeneration.First];
        schema.Properties["Id"] = new JsonSchemaProperty("Id", new JsonObject { ["type"] = "string" }, schema);
    }

    async Task Because() => _result = await Fold(Event(_created, 0));

    [Fact] void should_set_the_pascal_case_identifier() => Properties(_result)["Id"].ShouldEqual("key");
    [Fact] void should_not_set_the_camel_case_identifier() => Properties(_result).ContainsKey("id").ShouldBeFalse();
}
