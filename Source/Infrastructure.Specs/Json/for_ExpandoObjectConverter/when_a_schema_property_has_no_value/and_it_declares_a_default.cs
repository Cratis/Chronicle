// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Json.for_ExpandoObjectConverter.when_a_schema_property_has_no_value;

public class and_it_declares_a_default : Specification
{
    [Theory]
    [InlineData("""{"type":"integer","default":42}""", 42)]
    [InlineData("""{"type":"integer","default":null}""", null)]
    [InlineData("""{"type":["integer","null"],"default":42}""", 42)]
    [InlineData("""{"type":"string","default":"draft"}""", "draft")]
    public void should_read_the_declared_default_instead_of_the_type_default(string property, object? expected)
    {
        var schema = JsonSchema.FromJson($$$"""{"type":"object","properties":{"value":{{{property}}}}}""");
        var converter = new ExpandoObjectConverter(new TypeFormats());
        var fromObject = (IDictionary<string, object?>)converter.ToExpandoObject(new JsonObject(), schema);
        var fromBytes = (IDictionary<string, object?>)converter.ToExpandoObject(Encoding.UTF8.GetBytes("{}"), schema);

        fromObject.TryGetValue("value", out var objectValue);
        fromBytes.TryGetValue("value", out var byteValue);
        objectValue.ShouldEqual(expected);
        byteValue.ShouldEqual(expected);
    }
}
