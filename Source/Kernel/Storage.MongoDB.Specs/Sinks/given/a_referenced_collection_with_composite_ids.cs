// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.given;

/// <summary>
/// A read model whose referenced collection declares a composite identifier named id.
/// </summary>
public abstract class a_referenced_collection_with_composite_ids : Specification
{
    protected const string Items = "[items]";
    protected const string Identifier = "id";

    const string SchemaJson = """
        {
          "type": "object",
          "definitions": {
            "Item": { "type": "object", "properties": {
              "id": { "type": "object", "properties": { "scope": { "type": "string" }, "number": { "type": "integer" } } },
              "name": { "type": "string" }
            } },
            "Items": { "type": "array", "items": { "$ref": "#/definitions/Item" } }
          },
          "properties": {
            "id": { "type": "string" },
            "items": { "$ref": "#/definitions/Items" }
          }
        }
        """;

    protected ReadModelDefinition _definition;

    async Task Establish() => _definition = new ReadModelDefinition(
        "parents",
        "parents",
        "Parents",
        ReadModelOwner.Client,
        ReadModelSource.Code,
        ReadModelObserverType.Projection,
        ReadModelObserverIdentifier.Unspecified,
        SinkDefinition.None,
        new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = await JsonSchema.FromJsonAsync(SchemaJson) },
        []);
}
