// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Services.ReadModels.for_ReadModels.when_getting_instance_by_key;

public class and_the_instance_has_a_date_and_time : given.an_instance_with_initialization_state
{
    JsonObject _page;

    void Establish()
    {
        var schema = JsonSchema.FromJson("""
            {"type":"object","properties":{"date":{"type":"string","format":"date"},"time":{"type":"string","format":"time"}}}
            """);
        _readModelDefinition = _readModelDefinition with { Schemas = new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = schema } };
        _readModel.GetDefinition().Returns(_readModelDefinition);
        _values["date"] = new DateOnly(1990, 1, 2);
        _values["time"] = new TimeOnly(3, 4, 5).Add(TimeSpan.FromTicks(1200000));
    }

    async Task Because()
    {
        var byKey = await _service.GetInstanceByKey(new() { EventStore = "test-store", Namespace = "test-namespace", ReadModelIdentifier = _readModelDefinition.Identifier, ReadModelKey = "first" });
        var page = await _service.GetInstances(new() { EventStore = "test-store", Namespace = "test-namespace", ReadModel = _readModelDefinition.Identifier });
        _document = JsonNode.Parse(byKey.ReadModel)!.AsObject();
        _page = JsonNode.Parse(page.Instances.Single())!.AsObject();
    }

    [Theory]
    [InlineData("date", "1990-01-02")]
    [InlineData("time", "03:04:05.1200000")]
    void should_return_the_same_short_text_as_the_page(string property, string expected)
    {
        _page[property]!.GetValue<string>().ShouldEqual(expected);
        _document[property]!.GetValue<string>().ShouldEqual(_page[property]!.GetValue<string>());
    }
}
