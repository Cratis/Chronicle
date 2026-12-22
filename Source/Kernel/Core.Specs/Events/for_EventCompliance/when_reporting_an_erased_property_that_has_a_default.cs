// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Compliance.GDPR;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.ProtectedValues;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Compliance;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Events.for_EventCompliance;

/// <summary>
/// Defaults are filled after release. They must not stand in for an erased value, nor put back history that is withheld.
/// </summary>
public class when_reporting_an_erased_property_that_has_a_default : Specification
{
    const string Schema = """{"type":"object","properties":{"name":{"type":"string","default":"unknown","compliance":[{"metadataType":"PII","details":""}]},"reference":{"type":"string"},"quantity":{"type":"integer","default":42}}}""";

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task should_fill_only_what_was_released(bool reportErasure, bool isRevised)
    {
        var schema = await JsonSchema.FromJsonAsync(Schema);
        var keys = new InMemoryEncryptionKeyStorage();
        var encryption = new Encryption();
        var manager = new JsonSchemaMetadataManager(new KnownInstancesOf<IJsonSchemaMetadataValueHandler>(new PIICompliancePropertyValueHandler(new ManagedEncryptionKeyProvisioner(keys, encryption), keys, encryption)), NullLogger<JsonSchemaMetadataManager>.Instance);
        var converter = new ExpandoObjectConverter(new TypeFormats());
        var content = await manager.Apply("store", "tenant", schema, "subject", new JsonObject { ["name"] = "private", ["reference"] = "first" });
        var type = new EventType("person", 1);
        var context = EventContext.Empty with { EventStore = "store", Namespace = "tenant", Subject = "subject", EventType = type };
        var stored = new AppendedEvent(context, converter.ToExpandoObject(content, schema))
        {
            GenerationalContent = new Dictionary<int, string> { [1] = content.ToJsonString() },
            RevisedGeneration = isRevised ? new EventTypeGeneration(1) : null
        };
        var schemas = new Dictionary<EventType, EventTypeSchema> { [type] = new(type, EventTypeOwner.Client, EventTypeSource.Code, schema) };
        var compliance = new EventCompliance(manager, converter, new OwnGenerationSchemaCache());
        await keys.RecordErasureFor("store", "tenant", "subject");
        await keys.DeleteFor("store", "tenant", "subject");

        var released = (await (reportErasure ? compliance.ReleaseReportingErasure([stored], schemas) : compliance.ReleaseForPublicRead([stored], schemas))).Single();

        var current = converter.ToJsonObject(released.Content, schema);
        current["name"]!.GetValue<string>().ShouldEqual(string.Empty);
        current["quantity"]!.GetValue<int>().ShouldEqual(42);
        released.HistoryWithheld.ShouldEqual(isRevised);
        if (isRevised)
        {
            released.GenerationalContent.ShouldBeEmpty();
            return;
        }

        var generation = JsonNode.Parse(released.GenerationalContent[1])!;
        generation["name"]!.GetValue<string>().ShouldEqual(string.Empty);
        generation["quantity"]!.GetValue<int>().ShouldEqual(42);
    }
}
