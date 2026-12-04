// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ProjectionFutureParentKey;

public class when_encoding_an_awaited_parent : Specification
{
    static readonly JsonSchema _schema = JsonSchema.FromJson("""
        {
          "type": "object",
          "properties": {
            "parents": { "type": "array", "items": { "type": "object", "properties": {
              "integer": { "type": "integer", "format": "int64" },
              "decimal": { "type": "number", "format": "decimal" },
              "guid": { "type": "string", "format": "guid" },
              "text": { "type": "string" },
              "composite": { "type": "object", "properties": {
                "tenant": { "type": "string" }, "number": { "type": "integer" }
              } }
            } } }
          }
        }
        """);
    static readonly ReadModelDefinition _readModel = new(
        "model",
        "model",
        "Model",
        ReadModelOwner.None,
        ReadModelSource.Code,
        ReadModelObserverType.Projection,
        ReadModelObserverIdentifier.Unspecified,
        SinkDefinition.None,
        new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = _schema },
        []);
    static readonly TypeFormats _formats = new();

    [Theory]
    [InlineData(42)]
    [InlineData(42L)]
    [InlineData("0042")]
    public void should_render_equal_integers_identically(object value) => Canonical(value, "integer").ShouldEqual("42");

    [Theory]
    [InlineData("10.2500")]
    [InlineData("10.25")]
    public void should_render_equivalent_decimals_identically(string value)
    {
        Canonical(10.2500m, "decimal").ShouldEqual("10.25");
        Canonical(value, "decimal").ShouldEqual("10.25");
    }

    [Fact]
    public void should_render_a_guid_and_its_string_identically()
    {
        const string expected = "28e431c0-2909-49fa-9894-3350929e741f";
        var guid = Guid.Parse(expected);
        Canonical(guid, "guid").ShouldEqual(expected);
        Canonical(guid.ToString("B").ToUpperInvariant(), "guid").ShouldEqual(expected);
    }

    [Fact] public void should_preserve_the_string_spelling() => Canonical(" 0042 ", "text").ShouldEqual(" 0042 ");
    [Fact] public void should_reject_a_fraction_for_an_integer() => Canonical(42.5m, "integer").ShouldBeNull();
    [Fact] public void should_reject_integer_overflow() => Canonical(ulong.MaxValue, "integer").ShouldBeNull();
    [Fact] public void should_reject_a_number_for_a_guid() => Canonical(42, "guid").ShouldBeNull();
    [Fact] public void should_reject_a_rounded_decimal() => Canonical("0.00000000000000000000000000001", "decimal").ShouldBeNull();
    [Fact] public void should_fall_back_when_the_type_is_unknown() => Canonical("parent", "missing").ShouldBeNull();
    [Fact] public void should_fall_back_when_an_intermediate_property_is_missing() => Canonical(42, "missing.integer").ShouldBeNull();
    [Fact]
    public void should_fall_back_if_the_read_model_has_no_schema()
    {
        var modelWithoutSchemas = _readModel with { Schemas = new Dictionary<ReadModelGeneration, JsonSchema>() };
        ProjectionFutureParentKey.Canonical(KeyFor(42), "parents", "parents.integer", modelWithoutSchemas, _formats).ShouldBeNull();
    }

    [Fact] public void should_fall_back_at_the_root() => ProjectionFutureParentKey.Canonical(KeyFor(42), PropertyPath.Root, "parents.integer", _readModel, _formats).ShouldBeNull();

    [Fact]
    public void should_order_composite_members_and_use_their_schema_types()
    {
        var first = Canonical(JsonNode.Parse("""{"tenant":"one","number":42}"""), "composite");
        var reordered = Canonical(JsonNode.Parse("""{"number":"42","tenant":"one"}"""), "composite");
        var different = Canonical(JsonNode.Parse("""{"tenant":"two","number":42}"""), "composite");
        first.ShouldNotBeNull();
        reordered.ShouldEqual(first);
        different.ShouldNotEqual(first);
    }

    static string? Canonical(object value, string identifier) => ProjectionFutureParentKey.Canonical(KeyFor(value), "parents", $"parents.{identifier}", _readModel, _formats);

    static Key KeyFor(object value) => new(value, ArrayIndexers.NoIndexers);
}
