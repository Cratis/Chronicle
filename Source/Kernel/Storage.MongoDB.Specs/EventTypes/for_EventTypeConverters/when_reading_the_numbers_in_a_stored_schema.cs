// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.MongoDB.Events.EventTypes;

namespace Cratis.Chronicle.Storage.MongoDB.EventTypes.for_EventTypeConverters;

public class when_reading_the_numbers_in_a_stored_schema : Specification
{
    const string TextWithNumbers = "^0.10000000000000001 \\\"1.10E1\\\"$";
    static readonly string[] _declared =
    [
        "0.1", "19.90", "100.00", "1.0", "-0.0", "1e20", "1E-20", "1e300", "5E-324", "1.7976931348623157E+308", "0.30000000000000004",
        "42", "9007199254740993", "9223372036854775807", "-9223372036854775808"
    ];

    EventTypeDefinition _definition;
    JsonNode _fromDefinition;
    JsonNode _fromKernel;

    void Establish() => _definition = new(
        "some-event",
        EventTypeOwner.Client,
        false,
        [new(1, JsonSchema.FromJson($$$$"""{"type":"object","properties":{"price":{"type":"number","enum":[{{{{string.Join(',', _declared)}}}}]},"code":{"type":"string","pattern":"{{{{TextWithNumbers}}}}"}}}"""))],
        []);

    void Because()
    {
        var stored = _definition.ToMongoDB();
        _fromDefinition = PropertiesOf(stored.ToDefinition().Generations.Single().Schema);
        _fromKernel = PropertiesOf(stored.ToKernel().Schema);
    }

    [Theory]
    [InlineData("0.1", "0.1")]
    [InlineData("19.90", "19.9")]
    [InlineData("100.00", "100.0")]
    [InlineData("1.0", "1.0")]

    // The driver reuses one BsonDouble for zero, so the sign is lost when the schema is stored, before it is read.
    [InlineData("-0.0", "0.0")]
    [InlineData("1e20", "1E+20")]
    [InlineData("1E-20", "1E-20")]
    [InlineData("1e300", "1E+300")]
    [InlineData("5E-324", "5E-324")]
    [InlineData("1.7976931348623157E+308", "1.7976931348623157E+308")]
    [InlineData("0.30000000000000004", "0.30000000000000004")]
    [InlineData("42", "42")]
    [InlineData("9007199254740993", "9007199254740993")]
    [InlineData("9223372036854775807", "9223372036854775807")]
    [InlineData("-9223372036854775808", "-9223372036854775808")]
    void should_use_the_shortest_text_for(string declared, string expected) =>
        _fromDefinition["price"]!["enum"]![Array.IndexOf(_declared, declared)]!.ToJsonString().ShouldEqual(expected);

    [Fact] void should_keep_every_value_as_declared() => JsonNode.DeepEquals(_fromDefinition, PropertiesOf(_definition.Generations.Single().Schema)).ShouldBeTrue();
    [Fact] void should_read_a_single_generation_the_same_way() => _fromKernel.ToJsonString().ShouldEqual(_fromDefinition.ToJsonString());
    [Fact] void should_leave_numbers_in_text_as_they_are() => _fromDefinition["code"]!["pattern"]!.GetValue<string>().ShouldEqual("^0.10000000000000001 \"1.10E1\"$");

    static JsonNode PropertiesOf(JsonSchema schema) => JsonNode.Parse(schema.ToJson())!["properties"]!;
}
