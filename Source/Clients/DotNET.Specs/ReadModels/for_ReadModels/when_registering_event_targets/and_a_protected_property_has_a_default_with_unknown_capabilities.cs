// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.ReadModels.for_ReadModels.when_registering_event_targets;

public class and_a_protected_property_has_a_default_with_unknown_capabilities : given.an_event_target<and_a_protected_property_has_a_default_with_unknown_capabilities.CustomerRegistered>
{
    const string Precise = """{"type":"object","properties":{"email":{"type":"string","compliance":[{"metadataType":"PII","details":""}],"default":null}}}""";

    void Establish()
    {
        _schemaGenerator.GenerateLegacyEventType(typeof(CustomerRegistered)).Returns(JsonSchema.FromJson("""{"type":"object","properties":{"email":{"default":null}}}"""));
        _schemaGenerator.Generate(typeof(CustomerRegistered)).Returns(JsonSchema.FromJson(Precise));
    }

    Task Because() => Exercise();

    [Fact] void should_keep_the_protection_metadata() => _request.ReadModels.Single().Schema.ShouldEqual(Precise);

    [EventType, Public]
    public record CustomerRegistered(string? Email = null);
}
