// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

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
        {"type":"object","properties":{
            "date":{"type":"string","format":"date"},
            "time":{"type":"string","format":"time"},
            "fraction":{"type":"string","format":"time"},
            "optional":{"type":["string","null"],"format":"date?"},
            "nested":{"type":"object","properties":{"date":{"type":"string","format":"date"}}},
            "items":{"type":"array","items":{"type":"string","format":"time"}},
            "map":{"type":"object","additionalProperties":{"type":"string","format":"date"}},
            "dateTime":{"type":"string","format":"date-time"},
            "plain":{"type":"string"}
        }}
        """);

    void Because()
    {
        var schema = CreateSchema();
        var source = JsonNode.Parse("""
            {"date":"1990-01-02","time":"03:04:05","fraction":"03:04:05.1200000","optional":null,
             "nested":{"date":"1990-01-02"},"items":["03:04:05.0000001"],"map":{"entry":"1990-01-02T12:00:00"},
             "dateTime":"1990-01-02T12:00:00","plain":"1990-01-02T12:00:00"}
            """)!.AsObject();
        var state = _converter.ToExpandoObject(source, schema);
        _viaNodes = ReleasedClientValues.NormalizeReadModel(_converter.ToJsonObject(state, schema), schema).ToJsonString();
        _deliver(new("partition", [], state), new TaskCompletionSource<ReducerSubscriberResult>(TaskCreationOptions.RunContinuationsAsynchronously));
        _delivered = _deliveries.Single().InitialState!;
    }

    [Fact] void should_send_the_same_text_as_the_node_serializer() => _delivered.ShouldEqual(_viaNodes);

    [Fact]
    void should_only_shorten_dates_and_times() => _delivered.ShouldEqual(
        """{"date":"1990-01-02","time":"03:04:05","fraction":"03:04:05.1200000","optional":null,"nested":{"date":"1990-01-02"},"items":["03:04:05.0000001"],"map":{"entry":"1990-01-02"},"dateTime":"1990-01-02T12:00:00","plain":"1990-01-02T12:00:00"}""");
}
