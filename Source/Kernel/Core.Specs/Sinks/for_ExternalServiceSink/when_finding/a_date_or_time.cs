// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Sinks.for_ExternalServiceSink.when_finding;

public class a_date_or_time : given.a_sink
{
    [Theory]
    [InlineData("date", "1990-01-02")]
    [InlineData("date", "1990-01-02T12:00:00")]
    [InlineData("time", "03:04:05")]
    [InlineData("time", "0001-01-01T03:04:05")]
    public async Task should_read_both_wire_forms_as_typed_values(string format, string text)
    {
        var schema = JsonSchema.FromJson($$$$"""{"type":"object","properties":{"value":{"type":"string","format":"{{{{format}}}}"}}}""");
        var transport = new given.recording_transport();
        transport.Stored["customer-1"] = JsonNode.Parse($$$$"""{"Value":"{{{{text}}}}"}""")!.AsObject();
        var sink = CreateSink(schema, transport);
        object expected = format == "date" ? new DateOnly(1990, 1, 2) : new TimeOnly(3, 4, 5);

        var found = await sink.FindOrDefault("customer-1");

        ((IDictionary<string, object?>)found!)["value"].ShouldEqual(expected);
    }
}
