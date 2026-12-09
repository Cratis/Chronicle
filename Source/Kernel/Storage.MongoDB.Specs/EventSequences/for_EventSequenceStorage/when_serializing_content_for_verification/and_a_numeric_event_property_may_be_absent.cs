// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.EventTypes;
using Cratis.Chronicle.Storage.Identities;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Storage.MongoDB.EventSequences.for_EventSequenceStorage.when_serializing_content_for_verification;

public class and_a_numeric_event_property_may_be_absent : Specification
{
    [Theory]
    [InlineData("{}", false)]
    [InlineData("{\"value\":0}", true)]
    async Task should_preserve_whether_a_value_was_supplied(string payload, bool present)
    {
        var schema = await JsonSchema.FromJsonAsync("""
            {"type":"object","properties":{"value":{"type":"integer","format":"int32"}}}
            """);
        var converter = new Json.ExpandoObjectConverter(new TypeFormats());
        var sequence = new EventSequenceStorage(
            "store",
            "tenant",
            "log",
            Substitute.For<IEventStoreNamespaceDatabase>(),
            Substitute.For<IEventConverter>(),
            Substitute.For<IEventTypesStorage>(),
            Substitute.For<IIdentityStorage>(),
            converter,
            new JsonSerializerOptions(),
            NullLogger<EventSequenceStorage>.Instance);
        var content = converter.ToExpandoObject(JsonNode.Parse(payload)!.AsObject(), schema);
        var stored = JsonNode.Parse(sequence.SerializeContentForVerification(content, schema))!.AsObject();
        stored.ContainsKey("value").ShouldEqual(present);
    }
}
