// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Schemas.for_JsonSchemaMetadataManager;

namespace Cratis.Chronicle.Services.ReadModels.for_ReadModels.when_getting_instance_by_key;

public class and_the_stored_dates_are_null : given.an_instance_with_initialization_state
{
    Row _row;

    void Establish()
    {
        var schema = when_releasing_values_for_the_client.SchemaFor(typeof(Row));
        _readModelDefinition = _readModelDefinition with { Schemas = new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = schema } };
        _readModel.GetDefinition().Returns(_readModelDefinition);
        _values["day"] = null;
        _values["timestamp"] = null;
    }

    async Task Because()
    {
        using var client = when_releasing_values_for_the_client.CreateClient();
        var response = await _service.GetInstanceByKey(new() { EventStore = "test-store", Namespace = "test-namespace", ReadModelIdentifier = _readModelDefinition.Identifier, ReadModelKey = "first" });
        _row = JsonSerializer.Deserialize<Row>(response.ReadModel, client.Options.JsonSerializerOptions)!;
    }

    [Fact] void should_read_the_row() => _row.Name.ShouldEqual("First");

    record Row(string Name, DateOnly Day, DateTime Timestamp);
}
