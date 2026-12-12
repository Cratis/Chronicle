// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ReferencedChildPaths;

public class when_checking_a_path_through_collections : Specification
{
    const string SchemaJson = """
        {
          "type": "object",
          "definitions": {
            "Nothing": { "type": "null" },
            "Child": { "type": "object", "properties": { "key": { "type": "string" } } },
            "Children": { "type": "array", "items": { "$ref": "#/definitions/Child" } }
          },
          "properties": {
            "referenced": { "$ref": "#/definitions/Children" },
            "optional": { "anyOf": [ { "type": "null" }, { "$ref": "#/definitions/Children" } ] },
            "inline": { "type": "array", "items": { "type": "object", "properties": { "key": { "type": "string" } } } },
            "nullableInline": { "anyOf": [ { "type": "null" }, { "type": "array", "items": { "type": "object", "properties": { "key": { "type": "string" } } } } ] },
            "inlineBesideNull": { "anyOf": [ { "$ref": "#/definitions/Nothing" }, { "type": "array", "items": { "type": "object", "properties": { "key": { "type": "string" } } } } ] },
            "nodes": {
              "type": "array",
              "items": { "type": "object", "properties": { "children": { "$ref": "#/properties/nodes" }, "key": { "type": "string" } } }
            }
          }
        }
        """;

    JsonSchema _schema;
    bool _referenced;
    bool _optional;
    bool _inline;
    bool _nullableInline;
    bool _inlineBesideNull;
    bool _recursive;
    bool _recursiveOnlyInline;
    bool _referencedEndsAtCollection;
    bool _referencedCollectionExcluded;

    async Task Establish() => _schema = await JsonSchema.FromJsonAsync(SchemaJson);

    void Because()
    {
        _referenced = ReferencedChildPaths.GoesThroughReference(_schema, new PropertyPath("[referenced].key"), false);
        _optional = ReferencedChildPaths.GoesThroughReference(_schema, new PropertyPath("[optional].key"), false);
        _inline = ReferencedChildPaths.GoesThroughReference(_schema, new PropertyPath("[inline].key"), false);
        _nullableInline = ReferencedChildPaths.GoesThroughReference(_schema, new PropertyPath("[nullableInline].key"), false);
        _inlineBesideNull = ReferencedChildPaths.GoesThroughReference(_schema, new PropertyPath("[inlineBesideNull].key"), false);
        _recursive = ReferencedChildPaths.GoesThroughReference(_schema, new PropertyPath("[nodes].[children].key"), false);
        _recursiveOnlyInline = ReferencedChildPaths.GoesThroughReference(_schema, new PropertyPath("[nodes].key"), false);
        _referencedEndsAtCollection = ReferencedChildPaths.GoesThroughReference(_schema, new PropertyPath("[referenced]"), true);
        _referencedCollectionExcluded = ReferencedChildPaths.GoesThroughReference(_schema, new PropertyPath("[referenced]"), false);
    }

    [Fact] void should_go_through_a_referenced_collection() => _referenced.ShouldBeTrue();
    [Fact] void should_go_through_a_nullable_referenced_collection() => _optional.ShouldBeTrue();
    [Fact] void should_go_through_a_referenced_collection_inside_an_inline_one() => _recursive.ShouldBeTrue();
    [Fact] void should_go_through_a_referenced_collection_when_the_path_ends_at_it() => _referencedEndsAtCollection.ShouldBeTrue();
    [Fact] void should_not_count_the_last_segment_when_the_path_ends_at_a_property() => _referencedCollectionExcluded.ShouldBeFalse();
    [Fact] void should_not_go_through_an_inline_collection() => _inline.ShouldBeFalse();
    [Fact] void should_not_go_through_a_nullable_inline_collection() => _nullableInline.ShouldBeFalse();
    [Fact] void should_not_go_through_an_inline_collection_beside_a_reference_to_null() => _inlineBesideNull.ShouldBeFalse();
    [Fact] void should_not_go_through_an_inline_collection_within_a_recursive_schema() => _recursiveOnlyInline.ShouldBeFalse();
}
