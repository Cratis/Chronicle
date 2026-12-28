// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Projections.for_Projection.when_folding_initial_values;

public class and_the_latest_schema_uses_a_pascal_case_identifier : given.a_projection_with_initial_values
{
    async Task Establish()
    {
        var schema = await JsonSchema.FromJsonAsync("""
            { "type": "object", "properties": {
              "Id": { "type": "string" }, "name": { "type": "string" },
              "value": { "type": "integer" }, "children": { "type": "array", "items": {
                "type": "object", "properties": { "id": { "type": "string" } }
              } }
            } }
            """);
        _readModel.GetDefinition().Returns(_model with
        {
            Schemas = new Dictionary<ReadModelGeneration, JsonSchema>(_model.Schemas) { [new ReadModelGeneration(2)] = schema }
        });
    }

    async Task Because() => _result = await Fold(Event(_created, 0));

    [Fact] void should_set_the_identifier_from_the_latest_schema() => Properties(_result)["Id"].ShouldEqual("key");
    [Fact] void should_not_set_the_identifier_from_the_first_schema() => Properties(_result).ContainsKey("id").ShouldBeFalse();
}
