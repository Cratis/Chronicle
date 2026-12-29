// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Contracts.ReadModels;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Schemas;
using ReadModelChangeType = Cratis.Chronicle.Concepts.ReadModels.ReadModelChangeType;

namespace Cratis.Chronicle.Services.ReadModels.for_ReadModels.when_watching;

public class and_the_instance_has_formatted_values : given.an_instance_with_initialization_state
{
    readonly TaskCompletionSource<ChangesetForwarder> _forwarder = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource<string> _streamed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    JsonObject _initial;
    JsonObject _change;
    JsonObject _storedChange;

    void Establish()
    {
        var schema = JsonSchema.FromJson("""
            {"type":"object","properties":{
                "date":{"type":"string","format":"date"},
                "time":{"type":"string","format":"time"},
                "items":{"type":"array","items":{"type":"string","format":"date"}},
                "nested":{"type":"object","properties":{"time":{"type":"string","format":"time"}}},
                "map":{"type":"object","additionalProperties":{"type":"string","format":"time"}},
                "optional":{"oneOf":[{"type":"null"},{"type":"string","format":"date"}]},
                "other":{"type":"string","format":"date"}}}
            """);
        _readModelDefinition = _readModelDefinition with { Schemas = new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = schema } };
        _readModel.GetDefinition().Returns(_readModelDefinition);
        _values["date"] = new DateOnly(1990, 1, 2);
        _values["time"] = new TimeOnly(3, 4, 5);
        _storedChange = JsonNode.Parse("""
            {"time":"0001-01-01T03:04:05","items":["1990-01-02T12:00:00"],
             "nested":{"time":"0001-01-01T03:04:05.0000001"},"map":{"entry":"0001-01-01T00:00:00"},
             "optional":"1990-01-02T12:00:00","other":"1990-01-02T12:00:00Z"}
            """)!.AsObject();
        _storedChange["date"] = JsonValue.Create(new DateTime(1990, 1, 2, 12, 0, 0, DateTimeKind.Unspecified));
        _grainFactory.GetGrain<IProjectionChangesetNotifier>(Arg.Any<string>()).Returns(Substitute.For<IProjectionChangesetNotifier>());
        _grainFactory.GetGrain<IReadModelChangesetSubscriber>(Arg.Any<string>()).Returns(Substitute.For<IReadModelChangesetSubscriber>());
        _changesetMediator.When(mediator => mediator.Subscribe(Arg.Any<Guid>(), Arg.Any<ChangesetForwarder>()))
            .Do(call => _forwarder.TrySetResult(call.Arg<ChangesetForwarder>()));
    }

    async Task Because()
    {
        var page = await _service.GetInstances(new() { EventStore = "test-store", Namespace = "test-namespace", ReadModel = _readModelDefinition.Identifier });
        _initial = JsonNode.Parse(page.Instances.Single())!.AsObject();
        using var subscription = _service.Watch(new WatchRequest { EventStore = "test-store", Namespace = "test-namespace", ReadModelIdentifier = _readModelDefinition.Identifier }).Subscribe(change =>
        {
            if (!change.Subscribed) _streamed.TrySetResult(change.ReadModel);
        });
        var forward = await _forwarder.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await forward("test-namespace", "first", _storedChange, new ReadModelChangeContext(ReadModelChangeType.Modified, 42UL, DateTimeOffset.UtcNow, CorrelationId.NotSet));
        _change = JsonNode.Parse(await _streamed.Task.WaitAsync(TimeSpan.FromSeconds(5)))!.AsObject();
    }

    [Theory]
    [InlineData("date")]
    [InlineData("time")]
    void should_match_the_first_answer(string property) => _change[property]!.GetValue<string>().ShouldEqual(_initial[property]!.GetValue<string>());

    [Theory]
    [InlineData("items", "0", "1990-01-02")]
    [InlineData("nested", "time", "03:04:05.0000001")]
    [InlineData("map", "entry", "00:00:00")]
    [InlineData("optional", null, "1990-01-02")]
    [InlineData("other", null, "1990-01-02T12:00:00Z")]
    void should_only_shorten_released_wire_forms(string property, string? member, string expected)
    {
        var node = _change[property]!;
        var value = node switch
        {
            JsonArray array => array[0],
            JsonObject obj when member is not null => obj[member],
            _ => node
        };
        value!.GetValue<string>().ShouldEqual(expected);
    }

    [Fact]
    void should_not_shorten_the_document_used_inside_the_kernel() =>
        _storedChange["date"]!.GetValue<DateTime>().ShouldEqual(new DateTime(1990, 1, 2, 12, 0, 0, DateTimeKind.Unspecified));
}
