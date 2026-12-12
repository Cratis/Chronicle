// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveKey;

public class when_resolving_a_key_with_array_indexers_through_a_referenced_array : given.a_resolve_key_step
{
    static readonly Guid _definitionIdentifier = Guid.Parse("11111111-1111-1111-1111-111111111111");
    static readonly Guid _recursiveIdentifier = Guid.Parse("22222222-2222-2222-2222-222222222222");

    void Establish()
    {
        _projection.TargetReadModelSchema.Returns(JsonSchema.FromJson(
            """
            {
                "type": "object",
                "definitions": {
                    "Child": { "type": "object", "properties": { "key": { "type": "string", "format": "guid" } } },
                    "Children": { "type": "array", "items": { "$ref": "#/definitions/Child" } }
                },
                "properties": {
                    "children": { "$ref": "#/definitions/Children" },
                    "nodes": {
                        "type": "array",
                        "items": {
                            "type": "object",
                            "properties": {
                                "key": { "type": "string", "format": "guid" },
                                "children": { "$ref": "#/properties/nodes" }
                            }
                        }
                    }
                }
            }
            """));

        ArrayIndexer[] indexers =
        [
            new(new PropertyPath("children"), new PropertyPath("key"), _definitionIdentifier.ToString()),
            new(new PropertyPath("nodes.children"), new PropertyPath("key"), _recursiveIdentifier.ToString())
        ];
        ResolverReturns(KeyResolverResult.Resolved(new Key("the-key", new ArrayIndexers(indexers))));
    }

    async Task Because() => _result = await _resolveKey.Perform(_projection, _context);

    [Fact] void should_convert_an_identifier_beneath_an_array_referenced_through_definitions() => _result.Key.ArrayIndexers.All.First().Identifier.ShouldEqual(_definitionIdentifier);
    [Fact] void should_convert_an_identifier_beneath_an_array_referenced_through_properties() => _result.Key.ArrayIndexers.All.Last().Identifier.ShouldEqual(_recursiveIdentifier);
}
