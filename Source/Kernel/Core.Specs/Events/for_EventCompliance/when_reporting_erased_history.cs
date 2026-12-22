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
using NSubstitute.ExceptionExtensions;

namespace Cratis.Chronicle.Events.for_EventCompliance;

public class when_reporting_erased_history : Specification
{
    const string Schema = """{"type":"object","properties":{"name":{"type":"string","compliance":[{"metadataType":"PII","details":""}]},"reference":{"type":"string"}}}""";

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    public async Task should_release_generation_content_only_when_unrevised(bool reportErasure, bool hasRevisions, bool hasRevisionMarker)
    {
        var schema = await JsonSchema.FromJsonAsync(Schema);
        var keys = new InMemoryEncryptionKeyStorage();
        var encryption = new Encryption();
        var manager = new JsonSchemaMetadataManager(new KnownInstancesOf<IJsonSchemaMetadataValueHandler>(new PIICompliancePropertyValueHandler(new ManagedEncryptionKeyProvisioner(keys, encryption), keys, encryption)), NullLogger<JsonSchemaMetadataManager>.Instance);
        var converter = new ExpandoObjectConverter(new TypeFormats());
        var first = await manager.Apply("store", "tenant", schema, "subject", new JsonObject { ["name"] = "private", ["reference"] = "first" });
        var second = await manager.Apply("store", "tenant", schema, "subject", new JsonObject { ["name"] = "private", ["reference"] = "second" });
        var firstType = new EventType("person", 1);
        var secondType = new EventType("person", 2);
        var context = EventContext.Empty with { EventStore = "store", Namespace = "tenant", Subject = "subject", EventType = secondType };
        var stored = new AppendedEvent(context, converter.ToExpandoObject(second, schema))
        {
            OriginalContent = hasRevisions ? first.ToJsonString() : string.Empty,
            GenerationalContent = new Dictionary<int, string> { [1] = first.ToJsonString(), [2] = second.ToJsonString() },
            Revisions = hasRevisions ? [new(2, context.CorrelationId, [], context.CausedBy, context.Occurred, second.ToJsonString())] : [],
            RevisedGeneration = hasRevisionMarker ? new EventTypeGeneration(2) : null
        };
        var compliance = new EventCompliance(manager, converter, new OwnGenerationSchemaCache());
        var schemas = new Dictionary<EventType, EventTypeSchema>
        {
            [firstType] = new(firstType, EventTypeOwner.Client, EventTypeSource.Code, schema),
            [secondType] = new(secondType, EventTypeOwner.Client, EventTypeSource.Code, schema)
        };
        await keys.RecordErasureFor("store", "tenant", "subject");
        await keys.DeleteFor("store", "tenant", "subject");

        var released = (await (reportErasure ? compliance.ReleaseReportingErasure([stored], schemas) : compliance.ReleaseForPublicRead([stored], schemas))).Single();

        converter.ToJsonObject(released.Content, schema)["name"]!.GetValue<string>().ShouldEqual(string.Empty);
        released.ErasedProperties.ShouldEqual<IEnumerable<string>>(reportErasure ? ["name"] : []);
        released.OriginalContent.ShouldEqual(string.Empty);
        released.Revisions.ShouldBeEmpty();
        released.RevisedGeneration.ShouldBeNull();
        if (hasRevisions || hasRevisionMarker)
        {
            released.GenerationalContent.ShouldBeEmpty();
        }
        else
        {
            var firstGeneration = JsonNode.Parse(released.GenerationalContent[1])!;
            firstGeneration["name"]!.GetValue<string>().ShouldEqual(string.Empty);
            firstGeneration["reference"]!.GetValue<string>().ShouldEqual("first");
            var secondGeneration = JsonNode.Parse(released.GenerationalContent[2])!;
            secondGeneration["name"]!.GetValue<string>().ShouldEqual(string.Empty);
            secondGeneration["reference"]!.GetValue<string>().ShouldEqual("second");
        }
    }

    [Fact]
    public async Task should_return_current_content_without_history_when_the_erasure_fence_is_unavailable()
    {
        var schema = await JsonSchema.FromJsonAsync(Schema);
        var converter = new ExpandoObjectConverter(new TypeFormats());
        var manager = Substitute.For<IJsonSchemaMetadataManager>();
        manager.ReleaseReportingErasedProperties("store", "tenant", schema, "subject", Arg.Any<JsonObject>())
            .ThrowsAsync(new EncryptionKeyFenceUnavailable("subject"));
        manager.Release("store", "tenant", schema, "subject", Arg.Any<JsonObject>())
            .Returns(new JsonObject { ["name"] = string.Empty, ["reference"] = "public" });
        var eventType = new EventType("person", 1);
        var context = EventContext.Empty with { EventStore = "store", Namespace = "tenant", Subject = "subject", EventType = eventType };
        var content = new JsonObject { ["name"] = "protected", ["reference"] = "public" };
        var stored = new AppendedEvent(context, converter.ToExpandoObject(content, schema))
        {
            OriginalContent = content.ToJsonString(),
            GenerationalContent = new Dictionary<int, string> { [1] = content.ToJsonString() },
            Revisions = [new(1, context.CorrelationId, [], context.CausedBy, context.Occurred, content.ToJsonString())]
        };
        var compliance = new EventCompliance(manager, converter, new OwnGenerationSchemaCache());
        var schemas = new Dictionary<EventType, EventTypeSchema> { [eventType] = new(eventType, EventTypeOwner.Client, EventTypeSource.Code, schema) };

        var released = (await compliance.ReleaseForPublicRead([stored], schemas)).Single();

        var current = converter.ToJsonObject(released.Content, schema);
        current["name"]!.GetValue<string>().ShouldEqual(string.Empty);
        current["reference"]!.GetValue<string>().ShouldEqual("public");
        released.ErasedProperties.ShouldBeEmpty();
        released.OriginalContent.ShouldEqual(string.Empty);
        released.Revisions.ShouldBeEmpty();
        released.GenerationalContent.ShouldBeEmpty();
    }
}
