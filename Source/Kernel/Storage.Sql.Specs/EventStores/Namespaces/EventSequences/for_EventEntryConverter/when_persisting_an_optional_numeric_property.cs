// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventEntryConverter;

public class when_persisting_an_optional_numeric_property : Specification
{
    [Theory]
    [InlineData("{}", false)]
    [InlineData("{\"value\":0}", true)]
    void should_preserve_whether_a_value_was_supplied(string payload, bool present)
    {
        var schema = JsonSchema.FromJson("""
            {"type":"object","properties":{"value":{"type":"integer","format":"int32"}}}
            """);
        var content = new ExpandoObjectConverter(new TypeFormats()).ToExpandoObject(JsonNode.Parse(payload)!.AsObject(), schema);
        var entry = new EventEntry();
        EventEntryConverter.UpdateContentForGeneration(entry, 1, content);
        var stored = EventEntryConverter.GetContentForGeneration(entry, 1);
        ((IDictionary<string, object?>)stored).ContainsKey("value").ShouldEqual(present);
    }
}
