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
    [InlineData("{\"$ref\":\"#/$defs/price\"}")]
    [InlineData("\"123.456789012345678901\"")]
    [InlineData("0.1234567890123456789012345678901234567")]
    void should_store_everything_else_as_the_driver_does(string value) =>
        SchemaWith(value).ToSchemaDocument().ShouldEqual(BsonDocument.Parse(SchemaWith(value).ToJson()));

    static JsonSchema SchemaWith(string value) =>
        JsonSchema.FromJson($$$$"""{"type":"object","properties":{"price":{"type":"number","default":{{{{value}}}}}}}""");

    static BsonValue DefaultOf(BsonDocument schema) => schema["properties"]["price"]["default"];
}
