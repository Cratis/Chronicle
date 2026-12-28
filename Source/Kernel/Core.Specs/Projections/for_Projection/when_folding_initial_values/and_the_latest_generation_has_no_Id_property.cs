// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Projections.for_Projection.when_folding_initial_values;

public class and_the_latest_generation_has_no_Id_property : given.a_projection_with_initial_values
{
    async Task Establish()
    {
        var first = await JsonSchema.FromJsonAsync("""{ "type": "object", "properties": { "Id": { "type": "string" } } }""");
        _readModel.GetDefinition().Returns(_model with
        {
            Schemas = new Dictionary<ReadModelGeneration, JsonSchema>
            {
                [ReadModelGeneration.First] = first,
                [new ReadModelGeneration(2)] = _model.Schemas[ReadModelGeneration.First]
            }
        });
    }

    async Task Because() => _result = await Fold(Event(_created, 0));

    [Fact] void should_set_the_identifier_from_the_latest_generation() => Properties(_result)["id"].ShouldEqual("key");
    [Fact] void should_not_set_the_identifier_from_the_first_generation() => Properties(_result).ContainsKey("Id").ShouldBeFalse();
}
