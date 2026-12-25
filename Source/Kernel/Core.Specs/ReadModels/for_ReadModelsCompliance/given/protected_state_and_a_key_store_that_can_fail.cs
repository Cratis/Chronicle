// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Compliance.GDPR;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.ProtectedValues;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Compliance;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsCompliance.given;

/// <summary>
/// Stored state with one [PII] and two [Encrypted] values, protected with real keys that are read through a store whose
/// answers can be changed.
/// </summary>
public class protected_state_and_a_key_store_that_can_fail : Specification
{
    protected const string Subject = "person-1";
    protected readonly InMemoryEncryptionKeyStorage _stored = new();
    protected IEncryptionKeyStorage _keys;
    protected Exception? _fenceFailure;
    protected Exception? _keyReadFailure;
    protected bool _keysAreMissing;
    protected bool _keysAreErased;
    protected JsonSchema _schema;
    protected ExpandoObjectConverter _converter;
    protected ReadModelsCompliance _compliance;
    protected ExpandoObject _state;

    async Task Establish()
    {
        _schema = await JsonSchema.FromJsonAsync(
            """
            {"type":"object","properties":{
              "email":{"type":"string","compliance":[{"metadataType":"PII","details":""}]},
              "apiKey":{"type":"string","security":[{"metadataType":"EncryptedSubject","details":""}]},
              "license":{"type":"string","security":[{"metadataType":"EncryptedGlobal","details":""}]},
              "status":{"type":"string"}
            }}
            """);
        _keys = Substitute.For<IEncryptionKeyStorage>();
        _keys.TryGetLatestFor(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<EncryptionKeyIdentifier>())
            .Returns(call => ReadKey(() => _stored.TryGetLatestFor(call.ArgAt<EventStoreName>(0), call.ArgAt<EventStoreNamespaceName>(1), call.ArgAt<EncryptionKeyIdentifier>(2))));
        _keys.TryGetAtRevisionFor(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<EncryptionKeyIdentifier>(), Arg.Any<EncryptionKeyRevision>())
            .Returns(call => ReadKey(() => ((IEncryptionKeyStorage)_stored).TryGetAtRevisionFor(call.ArgAt<EventStoreName>(0), call.ArgAt<EventStoreNamespaceName>(1), call.ArgAt<EncryptionKeyIdentifier>(2), call.ArgAt<EncryptionKeyRevision>(3))));
        _keys.GetOrAddWithRevisionFor(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<EncryptionKeyIdentifier>(), Arg.Any<EncryptionKey>())
            .Returns(call => ((IEncryptionKeyStorage)_stored).GetOrAddWithRevisionFor(call.ArgAt<EventStoreName>(0), call.ArgAt<EventStoreNamespaceName>(1), call.ArgAt<EncryptionKeyIdentifier>(2), call.ArgAt<EncryptionKey>(3)));
        _keys.GetErasureForRelease(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<EncryptionKeyIdentifier>())
            .Returns(_ => _fenceFailure is null
                ? Task.FromResult(_keysAreErased ? new EncryptionKeyErasure(1, [], false) : null)
                : Task.FromException<EncryptionKeyErasure?>(_fenceFailure));

        var encryption = new Encryption();
        var provisioner = new ManagedEncryptionKeyProvisioner(_keys, encryption);
        var manager = new JsonSchemaMetadataManager(
            new KnownInstancesOf<IJsonSchemaMetadataValueHandler>(
                new PIICompliancePropertyValueHandler(provisioner, _keys, encryption),
                new EncryptedSubjectValueHandler(provisioner, _keys, encryption),
                new EncryptedGlobalValueHandler(provisioner, _keys, encryption)),
            NullLogger<JsonSchemaMetadataManager>.Instance);
        _converter = new ExpandoObjectConverter(new TypeFormats());
        _compliance = new ReadModelsCompliance(manager, _converter);

        _state = await _compliance.Apply("store", "Default", _schema, Subject, Plain("ada@example.com", "subject-secret", "global-secret"));
    }

    protected static ExpandoObject Plain(string email, string apiKey, string license)
    {
        var instance = new ExpandoObject();
        var properties = (IDictionary<string, object?>)instance;
        properties["email"] = email;
        properties["apiKey"] = apiKey;
        properties["license"] = license;
        properties["status"] = "active";
        return instance;
    }

    protected Task<ExpandoObject> Release() => _compliance.Release("store", "Default", _schema, _state);

    protected Task<ExpandoObject> ReleaseForUpdate() => _compliance.ReleaseForUpdate("store", "Default", _schema, _state);

    protected string Json(ExpandoObject instance) => _converter.ToJsonObject(instance, _schema).ToJsonString();

    Task<EncryptionKeyAtRevision?> ReadKey(Func<Task<EncryptionKeyAtRevision?>> read)
    {
        if (_keyReadFailure is not null) return Task.FromException<EncryptionKeyAtRevision?>(_keyReadFailure);
        return _keysAreMissing ? Task.FromResult<EncryptionKeyAtRevision?>(null) : read();
    }
}
