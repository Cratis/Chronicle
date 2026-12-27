// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Projections.for_Projection.when_the_read_model_is_changed.given;

public class a_projection_that_has_been_read : for_Projection.given.a_projection_with_initial_values
{
    async Task Establish() => await Fold(Event(_created, 0));

    protected async Task<ReadModelDefinition> ReadModelWith(string identifier, string value)
    {
        var schema = await JsonSchema.FromJsonAsync($$"""
            { "type": "object", "properties": {
              "{{identifier}}": { "type": "string" }, "name": { "type": "string" },
              "value": {{value}}, "children": { "type": "array", "items": {
                "type": "object", "properties": { "id": { "type": "string" } }
              } }
            } }
            """);
        return _model with { Schemas = new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = schema } };
    }

    protected void Register(ReadModelDefinition definition)
    {
        _readModel.GetDefinition().Returns(definition);
        _announcedReadModels.Set(_announcedReadModels.Begin(), "store", [definition]);
    }
}
