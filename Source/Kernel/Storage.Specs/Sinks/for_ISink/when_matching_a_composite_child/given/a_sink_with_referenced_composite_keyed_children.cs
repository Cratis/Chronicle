// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sinks.for_ISink.when_matching_a_composite_child.given;

/// <summary>
/// The same children as <see cref="a_sink_with_composite_keyed_children{THarness}"/>, but the collection is a reference to an array definition.
/// </summary>
/// <typeparam name="THarness">The harness supplying the sink.</typeparam>
public abstract class a_sink_with_referenced_composite_keyed_children<THarness> : a_sink_with_composite_keyed_children<THarness>
    where THarness : ISinkHarness, new()
{
    const string ReferencedSchemaJson = """
        {
          "type": "object",
          "definitions": {
            "Child": {
              "type": "object",
              "properties": {
                "key": {
                  "type": "object",
                  "properties": {
                    "id": { "type": "string" },
                    "tenant": { "type": "string", "format": "guid" }
                  }
                },
                "name": { "type": "string" }
              }
            },
            "Children": { "type": "array", "items": { "$ref": "#/definitions/Child" } }
          },
          "properties": {
            "id": { "type": "string" },
            "lastUpdated": { "type": "string" },
            "children": { "$ref": "#/definitions/Children" }
          }
        }
        """;

    protected override string Schema => ReferencedSchemaJson;
}
