// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.InMemory.Identities;

namespace Cratis.Chronicle.Storage.InMemory.EventSequences.for_EventSequenceStorage;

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
        var storage = new EventSequenceStorage("store", "namespace", EventSequenceId.Log, new IdentityStorage());
        JsonNode.Parse(storage.SerializeContentForVerification(content, schema))!.AsObject().ContainsKey("value").ShouldEqual(present);
    }
}
