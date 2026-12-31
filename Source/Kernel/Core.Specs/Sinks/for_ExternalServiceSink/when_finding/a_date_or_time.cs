// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;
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
    [InlineData("date", "1990-01-02T00:00:00.0000000Z")]
    [InlineData("date", "1990-01-02T00:00:00+02:00")]
    [InlineData("time", "0001-01-01T03:04:05.0000000Z")]
    [InlineData("time", "03:04:05Z")]
    public async Task should_read_every_wire_form_as_typed_values(string format, string text)
    {
        var property = $$$$"""{"type":"string","format":"{{{{format}}}}"}""";
        var item = $$$$"""{"type":"object","properties":{"value":{{{{property}}}}}}""";
        var schema = await JsonSchema.FromJsonAsync($$$$"""
            {"type":"object","properties":{
                "value":{{{{property}}}},
                "optional":{"anyOf":[{"type":"null"},{{{{item}}}}]},
                "items":{"type":"array","items":{{{{item}}}}}
            }}
            """);
        var transport = new given.recording_transport();
        transport.Stored["customer-1"] = JsonNode.Parse($$$$"""
            {"Value":"{{{{text}}}}","optional":{"value":"{{{{text}}}}"},"items":[{"value":"{{{{text}}}}"}]}
            """)!.AsObject();
        var sink = CreateSink(schema, transport);
        object expected = format == "date" ? new DateOnly(1990, 1, 2) : new TimeOnly(3, 4, 5);

        var found = (IDictionary<string, object?>)(await sink.FindOrDefault("customer-1"))!;

        found["value"].ShouldEqual(expected);
        ValueOf(found["optional"]).ShouldEqual(expected);
        ValueOf(((IEnumerable)found["items"]!).Cast<object>().Single()).ShouldEqual(expected);
    }

    [Theory]
    [InlineData("date", "tomorrow")]
    [InlineData("date", "03:04:05Z")]
    [InlineData("time", "1990-01-02")]
    public async Task should_refuse_text_without_the_date_or_time(string format, string text)
    {
        var schema = await JsonSchema.FromJsonAsync($$$$"""{"type":"object","properties":{"value":{"type":"string","format":"{{{{format}}}}"}}}""");
        var transport = new given.recording_transport();
        transport.Stored["customer-1"] = new JsonObject { ["value"] = text };

        var error = await Catch.Exception(async () => await CreateSink(schema, transport).FindOrDefault("customer-1"));

        error.ShouldBeOfExactType<FormatException>();
    }

    static object? ValueOf(object? instance) => ((IDictionary<string, object?>)instance!)["value"];
}
