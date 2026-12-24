// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Compliance.GDPR;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Federation.given;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.ProtectedValues;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Compliance;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Events.for_EventCompliance.given;

public class an_event_for_delivery : Specification
{
    protected IEncryptionKeyStorage _keys;
    protected EventCompliance _compliance;
    protected CapturingLogger<EventCompliance> _logger = new();
    protected AppendedEvent _event;
    protected Dictionary<EventType, EventTypeSchema> _schemas;
    protected AppendedEvent[] _result;
    protected Exception _error;

    void Establish()
    {
        var encryption = new Encryption();
        var key = new EncryptionKeyAtRevision(encryption.GenerateKey(), EncryptionKeyRevision.Initial);
        _keys = Substitute.For<IEncryptionKeyStorage>();
        _keys.TryGetLatestFor(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<EncryptionKeyIdentifier>()).Returns(key);
        _keys.TryGetAtRevisionFor(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<EncryptionKeyIdentifier>(), Arg.Any<EncryptionKeyRevision>()).Returns(key);

        var provisioner = new ManagedEncryptionKeyProvisioner(_keys, encryption);
        var manager = new JsonSchemaMetadataManager(
            new KnownInstancesOf<IJsonSchemaMetadataValueHandler>(
                new PIICompliancePropertyValueHandler(provisioner, _keys, encryption),
                new EncryptedSubjectValueHandler(provisioner, _keys, encryption)),
            NullLogger<JsonSchemaMetadataManager>.Instance);
        var converter = new ExpandoObjectConverter(new TypeFormats());
        _compliance = new(manager, converter, new OwnGenerationSchemaCache(), logger: _logger);

        var eventType = new EventType("person-registered", EventTypeGeneration.First);
        var schema = JsonSchema.FromJson(
            """
            {"type":"object","properties":{
                "name":{"type":"string","compliance":[{"metadataType":"PII","details":""}]},
                "secret":{"type":"string","security":[{"metadataType":"EncryptedSubject","details":""}]}
            }}
            """);
        _schemas = new() { [eventType] = new(eventType, EventTypeOwner.Client, EventTypeSource.Code, schema) };

        string Encrypt(string value) => Convert.ToBase64String(encryption.Encrypt(Encoding.UTF8.GetBytes(value), key.Key, key.Revision));
        var content = new JsonObject { ["name"] = Encrypt("Ada"), ["secret"] = Encrypt("Lovelace") };
        var context = EventContext.Empty with { EventType = eventType, Subject = "person", Hash = "hash" };
        _event = new(context, converter.ToExpandoObject(content, schema))
        {
            GenerationalContent = new Dictionary<int, string> { [1] = content.ToJsonString() },
            GenerationalHashes = new Dictionary<int, EventHash> { [1] = "hash" }
        };
    }

    protected async Task ReleaseForDelivery() => _result = await _compliance.ReleaseForDelivery([_event], _schemas);
}
