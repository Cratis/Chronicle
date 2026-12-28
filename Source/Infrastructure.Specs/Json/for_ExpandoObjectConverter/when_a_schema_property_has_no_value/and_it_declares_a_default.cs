// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Json.for_ExpandoObjectConverter.when_a_schema_property_has_no_value;

public class and_it_declares_a_default : Specification
{
    [Theory]
    [InlineData("""{"type":"integer","default":42}""")]
    [InlineData("""{"type":["integer","null"],"default":42}""")]
    [InlineData("""{"type":"string","default":"draft"}""")]
    public void should_leave_it_absent(string property)
    {
        // The default of an absent property is filled where an event is released to a reader, never by conversion, so
        // neither an append nor a storage read writes or invents it.
        var schema = JsonSchema.FromJson($$$"""{"type":"object","properties":{"value":{{{property}}}}}""");
        var converter = new ExpandoObjectConverter(new TypeFormats());
        var fromObject = (IDictionary<string, object?>)converter.ToExpandoObject(new JsonObject(), schema);
        var fromBytes = (IDictionary<string, object?>)converter.ToExpandoObject(Encoding.UTF8.GetBytes("{}"), schema);
        var written = converter.ToJsonObject(new ExpandoObject(), schema);

        fromObject.ContainsKey("value").ShouldBeFalse();
        fromBytes.ContainsKey("value").ShouldBeFalse();
        written.ContainsKey("value").ShouldBeFalse();
    }
}
