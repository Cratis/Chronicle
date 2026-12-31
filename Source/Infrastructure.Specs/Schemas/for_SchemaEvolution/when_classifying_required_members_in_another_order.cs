// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Schemas.for_SchemaEvolution;

public class when_classifying_required_members_in_another_order : Specification
{
    const string Members = """{"first":{"type":"string"},"second":{"type":"string"},"third":{"type":"string"}}""";
    const string Stored = $$"""{"type":"object","required":["first","second"],"properties":{{Members}}}""";
    const string Reordered = $$"""{"type":"object","required":["second","first"],"properties":{{Members}}}""";
    const string MemberAdded = $$"""{"type":"object","required":["third","second","first"],"properties":{{Members}}}""";
    const string MemberReplaced = $$"""{"type":"object","required":["third","first"],"properties":{{Members}}}""";
    const string MemberRemoved = $$"""{"type":"object","required":["second"],"properties":{{Members}}}""";

    [Theory]
    [InlineData("SCHEMA")]
    [InlineData("""{"type":"object","properties":{"child":SCHEMA}}""")]
    [InlineData("""{"type":"object","properties":{"children":{"type":"array","items":SCHEMA}}}""")]
    [InlineData("""{"type":"object","properties":{"child":{"$ref":"#/$defs/child"}},"$defs":{"child":SCHEMA}}""")]
    [InlineData("""{"type":"object","properties":{"child":{"$ref":"#/definitions/child"}},"definitions":{"child":SCHEMA}}""")]
    public void should_compare_the_members_as_a_set(string container)
    {
        Classify(container, Stored, Reordered).ShouldEqual(SchemaEvolutionKind.Identical);
        Classify(container, Stored, MemberAdded).ShouldEqual(SchemaEvolutionKind.Breaking);
        Classify(container, Stored, MemberReplaced).ShouldEqual(SchemaEvolutionKind.Breaking);
        Classify(container, Stored, MemberRemoved).ShouldEqual(SchemaEvolutionKind.Breaking);
    }

    [Fact]
    void should_locate_an_added_member() =>
        JsonSchema.FromJson(Stored).DifferingKeywords(JsonSchema.FromJson(MemberAdded)).ShouldEqual(new SchemaDifference("$", "required"));

    [Fact]
    void should_keep_the_order_in_default_values() => Classify(
        """{"type":"object","properties":{"value":{"type":"object","default":{"required":SCHEMA}}}}""",
        """["first","second"]""",
        """["second","first"]""").ShouldEqual(SchemaEvolutionKind.Breaking);

    static SchemaEvolutionKind Classify(string container, string stored, string incoming) => SchemaEvolution.Classify(
        JsonSchema.FromJson(container.Replace("SCHEMA", stored, StringComparison.Ordinal)),
        JsonSchema.FromJson(container.Replace("SCHEMA", incoming, StringComparison.Ordinal)));
}
