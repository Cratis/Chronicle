// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Observation.Reducers.Clients;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Services.Observation.Reducers.for_Reducers;

public class when_delivering_formatted_initial_state : given.an_observation_stream
{
    readonly ExpandoObjectConverter _converter = new(new TypeFormats());
    string _viaNodes;
    string _delivered;

    protected override IExpandoObjectConverter CreateExpandoObjectConverter() => _converter;

    protected override JsonSchema CreateSchema() => JsonSchema.FromJson("""
        {"type":"object","$defs":{"home":{"type":"object","properties":{"date":{"type":"string","format":"date"}}}},"properties":{
            "date":{"type":"string","format":"date"},
            "time":{"type":"string","format":"time"},
            "fraction":{"type":"string","format":"time"},
            "optional":{"type":["string","null"],"format":"date?"},
            "nested":{"type":"object","properties":{"date":{"type":"string","format":"date"}}},
            "items":{"type":"array","items":{"type":"string","format":"time"}},
            "map":{"type":"object","additionalProperties":{"type":"string","format":"date"}},
            "dateTime":{"type":"string","format":"date-time"},
            "plain":{"type":"string"},
            "nullableHome":{"oneOf":[{"type":"null"},{"type":"object","properties":{"date":{"type":"string","format":"date"}}}]},
            "nullableHomes":{"type":"array","items":{"oneOf":[{"type":"null"},{"type":"object","properties":{"date":{"type":"string","format":"date"}}}]}},
            "homes":{"type":"array","items":{"type":"object","properties":{"date":{"type":"string","format":"date"}}}},
            "rows":{"type":"array","items":{"type":"array","items":{"type":"string","format":"date"}}},
            "homesByName":{"type":"object","additionalProperties":{"type":"object","properties":{"date":{"type":"string","format":"date"}}}},
            "referencedHome":{"$ref":"#/$defs/home"},
            "nonDates":{"type":"object","additionalProperties":{"type":"string","format":"date"}}
        }}
        """);

    void Because()
    {
        var schema = CreateSchema();
        var source = JsonNode.Parse("""
            {"date":"1990-01-02","time":"03:04:05","fraction":"03:04:05.1200000","optional":null,
             "nested":{"date":"1990-01-02"},"items":["03:04:05.0000001"],"map":{"entry":"1990-01-02T12:00:00"},
             "dateTime":"1990-01-02T12:00:00","plain":"1990-01-02T12:00:00",
             "nullableHome":{"date":"1990-01-02T12:00:00"},"nullableHomes":[{"date":"1990-01-02T12:00:00"},null],
             "homes":[{"date":"1990-01-02"}],"rows":[["1990-01-02"]],"homesByName":{"first":{"date":"1990-01-02T12:00:00"}},
             "referencedHome":{"date":"1990-01-02"},"nonDates":{"unknown":"not a date"}}
            """)!.AsObject();
        var state = _converter.ToExpandoObject(source, schema);
        _viaNodes = ReleasedClientValues.NormalizeReadModel(_converter.ToJsonObject(state, schema), schema).ToJsonString();
        _deliver(new("partition", [], state), new TaskCompletionSource<ReducerSubscriberResult>(TaskCreationOptions.RunContinuationsAsynchronously));
        _delivered = _deliveries.Single().InitialState!;
    }

    [Theory]
    [InlineData("date", "\"1990-01-02\"")]
    [InlineData("time", "\"03:04:05\"")]
    [InlineData("fraction", "\"03:04:05.1200000\"")]
    [InlineData("optional", "null")]
    [InlineData("nested", """{"date":"1990-01-02"}""")]
    [InlineData("items", """["03:04:05.0000001"]""")]
    [InlineData("map", """{"entry":"1990-01-02"}""")]
    [InlineData("dateTime", "\"1990-01-02T12:00:00\"")]
    [InlineData("plain", "\"1990-01-02T12:00:00\"")]
    [InlineData("nullableHome", """{"date":"1990-01-02"}""")]
    [InlineData("nullableHomes", """[{"date":"1990-01-02"},null]""")]
    [InlineData("homes", """[{"date":"1990-01-02"}]""")]
    [InlineData("rows", """[["1990-01-02"]]""")]
    [InlineData("homesByName", """{"first":{"date":"1990-01-02"}}""")]
    [InlineData("referencedHome", """{"date":"1990-01-02"}""")]
    [InlineData("nonDates", """{"unknown":"not a date"}""")]
    void should_send_the_same_text_as_the_node_serializer(string property, string expected)
    {
        using var nodes = JsonDocument.Parse(_viaNodes);
        using var stream = JsonDocument.Parse(_delivered);
        stream.RootElement.GetProperty(property).GetRawText().ShouldEqual(expected);
        stream.RootElement.GetProperty(property).GetRawText().ShouldEqual(nodes.RootElement.GetProperty(property).GetRawText());
    }
}
