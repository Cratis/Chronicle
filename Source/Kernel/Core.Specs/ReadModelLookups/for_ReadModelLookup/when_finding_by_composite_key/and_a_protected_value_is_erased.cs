// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Schemas.for_JsonSchemaMetadataManager;

namespace Cratis.Chronicle.ReadModelLookups.for_ReadModelLookup.when_finding_by_composite_key;

public class and_a_protected_value_is_erased : given.a_composite_key_read
{
    readonly JsonObject _released = new() { ["reference"] = string.Empty, ["date"] = "1990-01-02T12:00:00" };

    void Establish()
    {
        var schema = _definition.GetSchemaForLatestGeneration();
        var reference = new JsonSchemaProperty("reference", new JsonObject { ["type"] = "string", ["format"] = "guid" }, schema);
        when_releasing_values_for_the_client.Mark(reference);
        schema.Properties.Add(reference.Name, reference);
        schema.Properties.Add("date", new JsonSchemaProperty("date", new JsonObject { ["type"] = "string", ["format"] = "date" }, schema));
        _converter.ToJsonObject(Arg.Any<ExpandoObject>(), schema).Returns(_released);
    }

    Task Because() => Read();

    [Fact] void should_return_a_readable_reference() => JsonSerializer.Deserialize<JsonElement>(_result.ReadModel).GetProperty("reference").GetGuid().ShouldEqual(Guid.Empty);
    [Fact] void should_return_the_date_without_a_time() => JsonSerializer.Deserialize<JsonElement>(_result.ReadModel).GetProperty("date").GetString().ShouldEqual("1990-01-02");
    [Fact] void should_leave_the_released_document_unchanged() => _released["reference"]!.GetValue<string>().ShouldEqual(string.Empty);
}
