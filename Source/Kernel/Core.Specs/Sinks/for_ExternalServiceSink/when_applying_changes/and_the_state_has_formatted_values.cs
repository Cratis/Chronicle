// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

extern alias GoogleProtobuf;

using System.Dynamic;
using System.Text.Json.Nodes;
using Cratis.Chronicle.ExternalServices;
using Cratis.Chronicle.Schemas;
using GoogleProtobuf::Google.Protobuf;
using GoogleProtobuf::Google.Protobuf.WellKnownTypes;

namespace Cratis.Chronicle.Sinks.for_ExternalServiceSink.when_applying_changes;

public class and_the_state_has_formatted_values : given.a_sink
{
    const string Key = "customer-1";

    [Theory]
    [InlineData("date", "1990-01-02")]
    [InlineData("time", "03:04:05")]
    [InlineData("date-time", "1990-01-02T03:04:05Z")]
    [InlineData("date-time-offset", "1990-01-02T03:04:05+05:30")]
    [InlineData("duration", "1.03:04:05")]
    [InlineData("guid", "abcdefab-1234-4567-8901-abcdefabcdef")]
    public async Task should_send_the_schema_text_at_each_depth(string format, string expected)
    {
        var property = $$$$"""{"type":"string","format":"{{{{format}}}}"}""";
        var item = $$$$"""{"type":"object","properties":{"value":{{{{property}}}}}}""";
        var schema = await JsonSchema.FromJsonAsync($$$$"""
            {"type":"object","properties":{
                "value":{{{{property}}}},
                "nested":{{{{item}}}},
                "optional":{"oneOf":[{"type":"null"},{{{{item}}}}]},
                "items":{"type":"array","items":{{{{property}}}}}
            }}
            """);
        var transport = new given.recording_transport();
        var sink = CreateSink(schema, transport);
        var state = ValueState(format);
        ((IDictionary<string, object?>)state)["nested"] = ValueState(format);
        ((IDictionary<string, object?>)state)["optional"] = ValueState(format);
        ((IDictionary<string, object?>)state)["items"] = new[] { ((IDictionary<string, object?>)state)["value"] };

        var failures = await sink.ApplyChanges(Key, Fold(state, 5), 5);

        failures.ShouldBeEmpty();
        var sent = transport.Upserts.Single().State!;
        var expectedValues = (expected, expected, expected, expected);
        ReadTexts(JsonNode.Parse(sent.ToJsonString())!).ShouldEqual(expectedValues);
        var grpcBody = Struct.Parser.ParseFrom(ProtobufMessageEncoder.Encode(Struct.Descriptor, sent));
        ReadTexts(JsonNode.Parse(JsonFormatter.Default.Format(grpcBody))!).ShouldEqual(expectedValues);
    }

    [Theory]
    [InlineData("date", "1990-01-02", null)]
    [InlineData("date", "1990-01-02T00:00:00", null)]
    [InlineData("date", "1990-01-02T00:00:00.0000000Z", null)]
    [InlineData("date", "1990-01-02T00:00:00+02:00", null)]
    [InlineData("time", "03:04:05.0000000", null)]
    [InlineData("time", "0001-01-01T03:04:05.0000000Z", null)]
    [InlineData("time", "03:04:05+02:00", null)]
    [InlineData("date-time", "1990-01-02T03:04:05Z", null)]
    [InlineData("date-time-offset", "1990-01-01T21:34:05Z", null)]
    [InlineData("duration", "1.03:04:05", null)]
    [InlineData("guid", "abcdefab-1234-4567-8901-abcdefabcdef", null)]
    [InlineData("date", "1990-01-02T12:00:00", "1990-01-02")]
    [InlineData("time", "0001-01-01T03:04:05", "03:04:05")]
    [InlineData("time", "03:04:05.0000001", "03:04:05")]
    public async Task should_write_only_if_the_service_holds_a_different_value(string format, string readBack, string? written)
    {
        var schema = await JsonSchema.FromJsonAsync($$$$"""{"type":"object","properties":{"value":{"type":"string","format":"{{{{format}}}}"}}}""");
        var transport = new given.recording_transport();
        transport.Stored[Key] = new JsonObject { ["value"] = readBack };
        var sink = CreateSink(schema, transport);

        var failures = await sink.ApplyChanges(Key, Fold(ValueState(format), 5), 5);

        failures.ShouldBeEmpty();
        transport.Upserts.Select(write => write.State!["value"]!.GetValue<string>()).ToArray()
            .ShouldEqual(written is null ? [] : new[] { written });
    }

    static (string Root, string Nested, string Optional, string Item) ReadTexts(JsonNode body) =>
        (
            body["value"]!.GetValue<string>(),
            body["nested"]!["value"]!.GetValue<string>(),
            body["optional"]!["value"]!.GetValue<string>(),
            body["items"]![0]!.GetValue<string>());

    static ExpandoObject ValueState(string format)
    {
        var state = new ExpandoObject();
        ((IDictionary<string, object?>)state)["value"] = format switch
        {
            "date" => new DateOnly(1990, 1, 2),
            "time" => new TimeOnly(3, 4, 5),
            "date-time" => new DateTime(1990, 1, 2, 3, 4, 5, DateTimeKind.Utc),
            "date-time-offset" => new DateTimeOffset(1990, 1, 2, 3, 4, 5, TimeSpan.FromMinutes(330)),
            "duration" => new TimeSpan(1, 3, 4, 5),
            "guid" => Guid.Parse("abcdefab-1234-4567-8901-abcdefabcdef"),
            _ => throw new ArgumentOutOfRangeException(nameof(format))
        };
        return state;
    }
}
