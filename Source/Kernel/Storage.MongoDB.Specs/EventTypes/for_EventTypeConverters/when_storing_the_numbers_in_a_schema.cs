// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Schemas;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.EventTypes.for_EventTypeConverters;

public class when_storing_the_numbers_in_a_schema : Specification
{
    [Theory]
    [InlineData("123.456789012345678901")]
    [InlineData("-123.456789012345678901")]
    [InlineData("0.00000012345678901234567890")]
    [InlineData("79228162514264337593543950335")]
    [InlineData("18446744073709551615")]
    [InlineData("1.234567890123456789012345678901234")]
    void should_keep_the_text_of_a_number_the_driver_would_change(string number)
    {
        var stored = SchemaWith(number).ToSchemaDocument();

        DefaultOf(stored).BsonType.ShouldEqual(BsonType.Decimal128);
        JsonSchema.FromJson(stored.ToSchemaJson()).ToJson().ShouldEqual(SchemaWith(number).ToJson());
    }

    [Theory]
    [InlineData("0.1")]
    [InlineData("19.99")]
    [InlineData("19.90")]
    [InlineData("1.0")]
    [InlineData("0.0")]
    [InlineData("1e20")]
    [InlineData("42")]
    [InlineData("9223372036854775807")]
    [InlineData("{\"$date\":123}")]
    [InlineData("{\"$numberDouble\":\"1.5\"}")]
    [InlineData("{\"$numberDouble\":123.456789012345678901}")]
    [InlineData("{\"$ref\":\"#/$defs/price\"}")]
    [InlineData("\"123.456789012345678901\"")]
    [InlineData("0.1234567890123456789012345678901234567")]
    void should_store_everything_else_as_the_driver_does(string value) =>
        SchemaWith(value).ToSchemaDocument().ShouldEqual(BsonDocument.Parse(SchemaWith(value).ToJson()));

    [Theory]
    [InlineData("123.456789012345678901")]
    [InlineData("18446744073709551615")]
    [InlineData("10000000000000000000000000000000000000000")]
    [InlineData("1.234567890123456789E+18")]
    [InlineData("1.23456789012345678901E+50")]
    [InlineData("0.1")]
    void should_store_an_equal_value_again_after_reading_it(string number)
    {
        var stored = SchemaWith(number).ToSchemaDocument();

        DefaultOf(JsonSchema.FromJson(stored.ToSchemaJson()).ToSchemaDocument()).CompareTo(DefaultOf(stored)).ShouldEqual(0);
    }

    [Fact]
    void should_store_a_large_round_number_as_a_double() =>
        DefaultOf(SchemaWith("10000000000000000000000000000000000000000").ToSchemaDocument()).BsonType.ShouldEqual(BsonType.Double);

    [Fact]
    void should_keep_a_number_below_a_key_that_only_looks_like_the_notation_of_the_driver() =>
        DefaultOf(SchemaWith("""{"$amount":123.456789012345678901}""").ToSchemaDocument())["$amount"].BsonType.ShouldEqual(BsonType.Decimal128);

    [Fact]
    void should_keep_a_number_below_a_key_of_the_driver_that_is_not_the_first_key() =>
        DefaultOf(SchemaWith("""{"x":0,"$numberDouble":123.456789012345678901}""").ToSchemaDocument())["$numberDouble"].BsonType.ShouldEqual(BsonType.Decimal128);

    [Fact]
    void should_read_a_number_at_the_deepest_level_of_a_schema()
    {
        var schema = JsonSchema.FromJson($$"""{"examples":{{new string('[', 63)}}123.456789012345678901{{new string(']', 63)}}}""");

        JsonSchema.FromJson(schema.ToSchemaDocument().ToSchemaJson()).ToJson().ShouldEqual(schema.ToJson());
    }

    static JsonSchema SchemaWith(string value) =>
        JsonSchema.FromJson($$$$"""{"type":"object","properties":{"price":{"type":"number","default":{{{{value}}}}}}}""");

    static BsonValue DefaultOf(BsonDocument schema) => schema["properties"]["price"]["default"];
}
