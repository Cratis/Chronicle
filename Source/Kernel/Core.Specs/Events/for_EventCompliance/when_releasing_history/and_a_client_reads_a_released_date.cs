// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Schemas.for_JsonSchemaMetadataManager;
using Cratis.Chronicle.Schemas.for_JsonSchemaMetadataManager.given;

namespace Cratis.Chronicle.Events.for_EventCompliance.when_releasing_history;

public class and_a_client_reads_a_released_date : Specification
{
    const string ReleasedDate = "1990-01-02T12:00:00";
    ClientReleaseFixture _fixture;
    Concepts.Events.AppendedEvent _stored;
    Sequences.AppendedEvent _read;

    async Task Establish()
    {
        var schema = await Schemas.JsonSchema.FromJsonAsync("""
            {"type":"object","properties":{"date":{"type":"string","format":"date"},"name":{"type":"string"}}}
            """);
        when_releasing_values_for_the_client.Mark(schema.Properties["name"]);
        _fixture = new ClientReleaseFixture(schema);
        _stored = (await _fixture.Store(new JsonObject { ["date"] = "1990-01-02" }, "person", 1, erased: false)) with
        {
            OriginalContent = $$"""{"date":"{{ReleasedDate}}"}"""
        };
    }

    async Task Because() => _read = (await _fixture.ReadForClient(new JsonSerializerOptions(), _stored)).Single();

    [Fact]
    void should_keep_the_original_event_date_text() => JsonNode.Parse(_read.OriginalContent)!["date"]!.GetValue<string>().ShouldEqual(ReleasedDate);
}
