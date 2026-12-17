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

public class when_releasing_strictly : Specification
{
    const string Subject = "private-subject";
    static readonly EventType _eventType = new("person", 1);
    readonly JsonSchema _schema = JsonSchema.FromJson("""{"type":"object","properties":{"name":{"type":"string","compliance":[{"metadataType":"PII","details":""}]}}}""");
    readonly ExpandoObjectConverter _converter = new(new TypeFormats());

    [Theory]
    [InlineData(false, false, typeof(MissingEncryptionKey))]
    [InlineData(true, false, typeof(MissingEncryptionKey))]
    [InlineData(false, true, typeof(EncryptionKeyFenceUnavailable))]
    [InlineData(true, true, typeof(EncryptionKeyFenceUnavailable))]
    public async Task should_fail_instead_of_releasing_an_empty_value(bool historyOnly, bool fenceUnavailable, Type expectedCause)
    {
        var encryption = new Encryption();
        var keys = Substitute.For<IEncryptionKeyStorage>();
        if (fenceUnavailable)
        {
            keys.GetErasureForRelease("store", "tenant", Subject).ThrowsAsync(new EncryptionKeyFenceUnavailable(Subject));
        }

        var content = new JsonObject
        {
            ["name"] = ProtectedValueCodec.Encrypt(encryption, encryption.GenerateKey(), JsonValue.Create("private-value"), EncryptionKeyRevision.Initial)
        };
        var stored = StoredEvent(content, historyOnly);
        var compliance = new EventCompliance(CreateManager(keys, encryption), _converter, new OwnGenerationSchemaCache());

        var error = await Assert.ThrowsAsync<SchemaMetadataActionFailed>(() => compliance.ReleaseStrict([stored], Schemas()));

        error.InnerException!.GetType().ShouldEqual(expectedCause);
    }

    [Fact]
    public async Task should_release_empty_current_content_and_history_after_recorded_erasure()
    {
        var encryption = new Encryption();
        var keys = new InMemoryEncryptionKeyStorage();
        var manager = CreateManager(keys, encryption);
        var content = await manager.Apply("store", "tenant", _schema, Subject, new JsonObject { ["name"] = "private-value" });
        var stored = StoredEvent(content, historyOnly: false);
        var compliance = new EventCompliance(manager, _converter, new OwnGenerationSchemaCache());
        await keys.RecordErasureFor("store", "tenant", Subject);
        await keys.DeleteFor("store", "tenant", Subject);

        var released = (await compliance.ReleaseStrict([stored], Schemas())).Single();

        _converter.ToJsonObject(released.Content, _schema)["name"]!.GetValue<string>().ShouldEqual(string.Empty);
        JsonNode.Parse(released.GenerationalContent[1])!["name"]!.GetValue<string>().ShouldEqual(string.Empty);
        JsonNode.Parse(released.OriginalContent)!["name"]!.GetValue<string>().ShouldEqual(string.Empty);
        JsonNode.Parse(released.Revisions.Single().Content)!["name"]!.GetValue<string>().ShouldEqual(string.Empty);
    }

    static JsonSchemaMetadataManager CreateManager(IEncryptionKeyStorage keys, Encryption encryption) =>
        new(new KnownInstancesOf<IJsonSchemaMetadataValueHandler>(new PIICompliancePropertyValueHandler(new ManagedEncryptionKeyProvisioner(keys, encryption), keys, encryption)), NullLogger<JsonSchemaMetadataManager>.Instance);

    AppendedEvent StoredEvent(JsonObject content, bool historyOnly)
    {
        var context = EventContext.Empty with { EventStore = "store", Namespace = "tenant", Subject = Subject, EventType = _eventType };
        return new(context, _converter.ToExpandoObject(historyOnly ? new JsonObject() : content, _schema))
        {
            GenerationalContent = new Dictionary<int, string> { [1] = content.ToJsonString() },
            OriginalContent = content.ToJsonString(),
            Revisions = [new(1, context.CorrelationId, [], context.CausedBy, context.Occurred, content.ToJsonString())]
        };
    }

    Dictionary<EventType, EventTypeSchema> Schemas() => new()
    {
        [_eventType] = new(_eventType, EventTypeOwner.Client, EventTypeSource.Code, _schema)
    };
}
