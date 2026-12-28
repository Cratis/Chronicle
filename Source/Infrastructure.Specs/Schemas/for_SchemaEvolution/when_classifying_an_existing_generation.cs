// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Schemas.for_SchemaEvolution;

public class when_classifying_an_existing_generation : Specification
{
    const string Stored = """{"type":"object","properties":{"name":{"type":"string"}}}""";

    [Theory]
    [InlineData(Stored, SchemaEvolutionKind.Identical)]
    [InlineData("""{"type":"object","properties":{"name":{"type":"string"},"age":{"type":"integer"}}}""", SchemaEvolutionKind.Additive)]
    [InlineData("""{"type":"object","properties":{"name":{"type":"string"},"age":{"type":"integer","default":0}}}""", SchemaEvolutionKind.Additive)]
    [InlineData("""{"type":"object","properties":{"name":{"type":"string"},"age":{"type":["integer","null"]}}}""", SchemaEvolutionKind.Additive)]
    [InlineData("""{"type":"object","properties":{"name":{"type":"string"},"age":{"type":["integer","null"],"default":42}}}""", SchemaEvolutionKind.Additive)]
    [InlineData("""{"type":"object","required":["age"],"properties":{"name":{"type":"string"},"age":{"type":"integer"}}}""", SchemaEvolutionKind.Additive)]
    [InlineData("""{"type":"object","required":["age"],"properties":{"name":{"type":"string"},"age":{"type":"integer","default":0}}}""", SchemaEvolutionKind.Additive)]
    [InlineData("""{"type":"object","required":["age"],"properties":{"name":{"type":"string"},"age":{"type":["integer","null"]}}}""", SchemaEvolutionKind.Additive)]
    [InlineData("""{"type":"object","required":["age"],"properties":{"name":{"type":"string"},"age":{"type":["integer","null"],"default":42}}}""", SchemaEvolutionKind.Additive)]
    [InlineData("""{"type":"object","required":["born"],"properties":{"name":{"type":"string"},"born":{"type":"string","format":"date-time?"}}}""", SchemaEvolutionKind.Additive)]
    [InlineData("""{"type":"object","required":["born"],"properties":{"name":{"type":"string"},"born":{"type":"string","format":"?"}}}""", SchemaEvolutionKind.Additive)]
    [InlineData("""{"type":"object","required":["Name"],"properties":{"name":{"type":"string"},"Name":{"type":"string","format":"?"}}}""", SchemaEvolutionKind.Breaking)]
    [InlineData("""{"type":"object","required":["Name"],"properties":{"name":{"type":"string"},"Name":{"type":"string","default":"Ada"}}}""", SchemaEvolutionKind.Breaking)]
    [InlineData("""{"type":"object","properties":{"name":{"type":"string"},"Name":{"type":"string"}}}""", SchemaEvolutionKind.Breaking)]
    [InlineData("""{"type":"object","allOf":[{"type":"object","properties":{"Name":{"type":"string"}}}],"properties":{"name":{"type":"string"}}}""", SchemaEvolutionKind.Breaking)]
    [InlineData("""{"type":"object","properties":{"name":{"type":"string","description":"annotation"}}}""", SchemaEvolutionKind.Identical)]
    [InlineData("""{"type":"object","properties":{"name":{"type":["string","null"]}}}""", SchemaEvolutionKind.Breaking)]
    [InlineData("""{"type":"object","properties":{}}""", SchemaEvolutionKind.Subset)]
    [InlineData("""{"type":"object","properties":{"name":{"type":"integer"}}}""", SchemaEvolutionKind.Breaking)]
    [InlineData("""{"type":"object","required":["name"],"properties":{"name":{"type":"string"}}}""", SchemaEvolutionKind.Breaking)]
    [InlineData("""{"type":"object","properties":{"name":{"type":"string","maxLength":5},"age":{"type":"integer"}}}""", SchemaEvolutionKind.Breaking)]
    [InlineData("""{"type":"object","additionalProperties":false,"properties":{"name":{"type":"string"},"age":{"type":"integer"}}}""", SchemaEvolutionKind.Breaking)]
    public void should_classify_the_change(string incoming, SchemaEvolutionKind expected) =>
        SchemaEvolution.Classify(JsonSchema.FromJson(Stored), JsonSchema.FromJson(incoming)).ShouldEqual(expected);

    [Theory]
    [InlineData("""{"type":"string"}""", SchemaEvolutionKind.Tolerated)]
    [InlineData("""{"type":"integer"}""", SchemaEvolutionKind.Breaking)]
    public void should_tolerate_required_only_when_the_marked_property_still_matches(string property, SchemaEvolutionKind expected) => SchemaEvolution.Classify(
        JsonSchema.FromJson("""{"type":"object","properties":{"name":{"type":"string","x-addedInPlace":true}}}"""),
        JsonSchema.FromJson($$$"""{"type":"object","required":["name"],"properties":{"name":{{{property}}}}}""")).ShouldEqual(expected);

    [Fact]
    void should_recognize_an_older_client() => SchemaEvolution.Classify(
        JsonSchema.FromJson("""{"type":"object","properties":{"name":{"type":"string"},"age":{"type":"integer"}}}"""),
        JsonSchema.FromJson(Stored)).ShouldEqual(SchemaEvolutionKind.Subset);

    [Theory]
    [InlineData("""{"type":"object","required":["age"],"properties":{"name":{"type":"string"},"age":{"type":["integer","null"]}}}""")]
    [InlineData("""{"type":"object","required":["age"],"properties":{"name":{"type":"string"},"age":{"type":"integer","default":0}}}""")]
    [InlineData("""{"type":"object","required":["born"],"properties":{"name":{"type":"string"},"born":{"type":"string","format":"date-time?"}}}""")]
    public void should_recognize_an_older_client_after_a_required_nullable_or_defaulted_addition(string stored) => SchemaEvolution.Classify(
        JsonSchema.FromJson(stored), JsonSchema.FromJson(Stored)).ShouldEqual(SchemaEvolutionKind.Subset);

    [Fact]
    void should_not_recognize_an_older_client_of_names_differing_only_in_case() => SchemaEvolution.Classify(
        JsonSchema.FromJson("""{"type":"object","required":["Name"],"properties":{"name":{"type":"string"},"Name":{"type":["string","null"]}}}"""),
        JsonSchema.FromJson(Stored)).ShouldEqual(SchemaEvolutionKind.Breaking);

    [Fact]
    void should_reject_names_differing_only_in_case_in_an_inheriting_child() => SchemaEvolution.Classify(
        JsonSchema.FromJson("""{"type":"object","properties":{"child":{"$ref":"#/$defs/child"}},"$defs":{"base":{"type":"object","properties":{"name":{"type":"string"}}},"child":{"type":"object","allOf":[{"$ref":"#/$defs/base"}]}}}"""),
        JsonSchema.FromJson("""{"type":"object","properties":{"child":{"$ref":"#/$defs/child"}},"$defs":{"base":{"type":"object","properties":{"name":{"type":"string"}}},"child":{"type":"object","required":["Name"],"allOf":[{"$ref":"#/$defs/base"}],"properties":{"Name":{"type":"string","format":"?"}}}}}""")).ShouldEqual(SchemaEvolutionKind.Breaking);

    [Fact]
    void should_reject_a_case_collision_in_the_second_resource_scope()
    {
        const string incoming = """
            {
              "type": "object",
              "properties": {
                "name": { "type": "string" },
                "first": {
                  "$id": "https://example.com/first",
                  "properties": {
                    "child": { "allOf": [{ "$ref": "#/$defs/base" }], "properties": { "name": { "type": "string" } } }
                  },
                  "$defs": { "base": { "properties": { "next": { "$ref": "#/$defs/base" } } } }
                },
                "second": {
                  "$id": "https://example.com/second",
                  "properties": {
                    "child": { "allOf": [{ "$ref": "#/$defs/base" }], "properties": { "name": { "type": "string" } } }
                  },
                  "$defs": { "base": { "properties": { "Name": { "type": "string" } } } }
                }
              }
            }
            """;

        SchemaEvolution.Classify(JsonSchema.FromJson(Stored), JsonSchema.FromJson(incoming)).ShouldEqual(SchemaEvolutionKind.Breaking);
    }

    [Fact]
    void should_ignore_names_differing_only_in_case_in_examples() => SchemaEvolution.Classify(
        JsonSchema.FromJson("""{"type":"object","examples":[{"properties":{"a":1,"A":2}}],"properties":{"name":{"type":"string"}}}"""),
        JsonSchema.FromJson("""{"type":"object","examples":[{"properties":{"a":1,"A":2}}],"properties":{"name":{"type":"string"},"age":{"type":"integer"}}}""")).ShouldEqual(SchemaEvolutionKind.Additive);

    [Fact]
    void should_reject_missing_protection_on_a_subset() => SchemaEvolution.Classify(
        JsonSchema.FromJson("""{"type":"object","properties":{"name":{"type":"string","security":"protected"},"age":{"type":"integer"}}}"""),
        JsonSchema.FromJson(Stored)).ShouldEqual(SchemaEvolutionKind.Breaking);

    [Fact]
    void should_tolerate_nullable_format_markers() => SchemaEvolution.Classify(
        JsonSchema.FromJson("""{"type":"object","properties":{"name":{"type":"string","format":"uuid"}}}"""),
        JsonSchema.FromJson("""{"type":"object","properties":{"name":{"type":"string","format":"uuid?"}}}""")).ShouldEqual(SchemaEvolutionKind.Tolerated);

    [Fact]
    void should_check_referenced_definitions() => SchemaEvolution.Classify(
        JsonSchema.FromJson("""{"type":"object","properties":{"name":{"$ref":"#/$defs/name"}},"$defs":{"name":{"type":"string"}}}"""),
        JsonSchema.FromJson("""{"type":"object","properties":{"name":{"$ref":"#/$defs/name"},"age":{"type":"integer"}},"$defs":{"name":{"type":"integer"}}}""")).ShouldEqual(SchemaEvolutionKind.Breaking);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void should_reject_a_required_boolean_property_in_an_existing_definition(bool declaration) => SchemaEvolution.Classify(
        JsonSchema.FromJson("""{"type":"object","properties":{"item":{"$ref":"#/$defs/item"}},"$defs":{"item":{"type":"object","properties":{"name":{"type":"string"}}}}}"""),
        JsonSchema.FromJson($$$"""
            {"type":"object","properties":{"item":{"$ref":"#/$defs/item"}},
             "$defs":{"item":{"type":"object","required":["extra"],"properties":{
               "name":{"type":"string"},"extra":{{{(declaration ? "true" : "false")}}}
             } } }
            }
            """)).ShouldEqual(SchemaEvolutionKind.Breaking);

    [Fact]
    void should_check_nested_properties() => SchemaEvolution.Classify(
        JsonSchema.FromJson("""{"type":"object","properties":{"address":{"type":"object","properties":{"city":{"type":"string"}}}}}"""),
        JsonSchema.FromJson("""{"type":"object","properties":{"address":{"type":"object","properties":{"city":{"type":"string"},"street":{"type":"string"}}}}}""")).ShouldEqual(SchemaEvolutionKind.Additive);
}
