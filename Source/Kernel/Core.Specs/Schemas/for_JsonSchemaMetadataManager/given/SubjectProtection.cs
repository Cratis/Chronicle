// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Compliance.GDPR;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.ProtectedValues;
using Cratis.Chronicle.Storage.Compliance;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Schemas.for_JsonSchemaMetadataManager.given;

internal class SubjectProtection
{
    readonly InMemoryEncryptionKeyStorage _keys = new();

    internal SubjectProtection()
    {
        Manager = CreateManager(_keys);
    }

    internal JsonSchemaMetadataManager Manager { get; }

    internal async Task Erase(EventStoreName store, EventStoreNamespaceName ns, string subject)
    {
        await _keys.RecordErasureFor(store, ns, subject);
        await _keys.DeleteFor(store, ns, subject);
    }

    /// <summary>
    /// Creates a manager for the same protected values whose key store cannot read the erasure fence.
    /// </summary>
    /// <param name="failure">The failure of the key store.</param>
    /// <returns>The manager.</returns>
    internal JsonSchemaMetadataManager ManagerWithUnreadableFence(Exception failure)
    {
        var keys = Substitute.For<IEncryptionKeyStorage>();
        keys.GetErasureForRelease(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<EncryptionKeyIdentifier>())
            .Returns(_ => Task.FromException<EncryptionKeyErasure?>(failure));
        return CreateManager(keys);
    }

    /// <summary>
    /// Creates a manager for the same protected values whose key store cannot read keys.
    /// </summary>
    /// <param name="failure">The failure of the key store.</param>
    /// <returns>The manager.</returns>
    internal JsonSchemaMetadataManager ManagerWithUnreadableKeys(Exception failure)
    {
        var keys = Substitute.For<IEncryptionKeyStorage>();
        keys.GetErasureForRelease(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<EncryptionKeyIdentifier>())
            .Returns(Task.FromResult<EncryptionKeyErasure?>(null));
        keys.TryGetLatestFor(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<EncryptionKeyIdentifier>())
            .Returns(_ => Task.FromException<EncryptionKeyAtRevision?>(failure));
        keys.TryGetAtRevisionFor(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<EncryptionKeyIdentifier>(), Arg.Any<EncryptionKeyRevision>())
            .Returns(_ => Task.FromException<EncryptionKeyAtRevision?>(failure));
        return CreateManager(keys);
    }

    /// <summary>
    /// Creates a manager whose key cannot decrypt the stored values.
    /// </summary>
    /// <returns>The manager.</returns>
    internal JsonSchemaMetadataManager ManagerWithWrongKey()
    {
        var key = new Encryption().GenerateKey();
        var keys = Substitute.For<IEncryptionKeyStorage>();
        keys.GetErasureForRelease(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<EncryptionKeyIdentifier>())
            .Returns(Task.FromResult<EncryptionKeyErasure?>(null));
        keys.TryGetLatestFor(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<EncryptionKeyIdentifier>())
            .Returns(Task.FromResult<EncryptionKeyAtRevision?>(new(key, new(1))));
        keys.TryGetAtRevisionFor(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<EncryptionKeyIdentifier>(), Arg.Any<EncryptionKeyRevision>())
            .Returns(call => Task.FromResult<EncryptionKeyAtRevision?>(new(key, call.ArgAt<EncryptionKeyRevision>(3))));
        return CreateManager(keys);
    }

    JsonSchemaMetadataManager CreateManager(IEncryptionKeyStorage keys)
    {
        var encryption = new Encryption();
        var provisioner = new ManagedEncryptionKeyProvisioner(_keys, encryption);
        return new(
            new KnownInstancesOf<IJsonSchemaMetadataValueHandler>(
                new PIICompliancePropertyValueHandler(provisioner, keys, encryption),
                new EncryptedSubjectValueHandler(provisioner, keys, encryption)),
            NullLogger<JsonSchemaMetadataManager>.Instance);
    }
}
