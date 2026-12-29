// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Json.for_ExpandoObjectConverter;

public class when_writing_unreadable_scalar_values : Specification
{
    [Theory]
    [InlineData(JsonObjectType.String, "date", "not-a-date")]
    [InlineData(JsonObjectType.String, "time", "not-a-time")]
    [InlineData(JsonObjectType.String, "date-time-offset", "not-an-instant")]
    [InlineData(JsonObjectType.String, "duration", "not-a-duration")]
    [InlineData(JsonObjectType.String, "guid", "not-a-guid")]
    [InlineData(JsonObjectType.Integer, null, "99999999999")]
    [InlineData(JsonObjectType.Number, null, "not-a-number")]
    [InlineData(JsonObjectType.Boolean, null, "not-a-boolean")]
    [InlineData(JsonObjectType.String, "date", "")]
    [InlineData(JsonObjectType.Integer, null, "")]
    void should_write_null_without_omitting_the_property(JsonObjectType type, string? format, string input)
    {
        var schema = new JsonSchema { Type = JsonObjectType.Object };
        schema.Properties["value"] = new JsonSchemaProperty { Type = type, Format = format };
        var state = new ExpandoObject();
        ((IDictionary<string, object?>)state)["value"] = input;
        var converter = new ExpandoObjectConverter(new TypeFormats());

        var result = converter.ToJsonObject(state, schema);

        result.ContainsKey("value").ShouldBeTrue();
        result["value"].ShouldBeNull();
    }
}
