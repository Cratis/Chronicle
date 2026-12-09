// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

extern alias KernelConcepts;
extern alias KernelCore;

using Cratis.Chronicle.Json;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Compliance;
using Cratis.Types;
using KernelConcepts::Cratis.Chronicle.Compliance;
using KernelCompliance = KernelCore::Cratis.Chronicle.Compliance;
using KernelConceptsNs = KernelConcepts::Cratis.Chronicle.Concepts;
using KernelEvents = KernelCore::Cratis.Chronicle.Events;
using KernelGDPR = KernelCore::Cratis.Chronicle.Compliance.GDPR;
using KernelProtectedValues = KernelCore::Cratis.Chronicle.ProtectedValues;
using KernelReadModels = KernelCore::Cratis.Chronicle.ReadModels;
using KernelSchemas = KernelCore::Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Testing.Compliance;

/// <summary>
/// Represents the shared event compliance stack and key storage for one in-process scenario.
/// </summary>
/// <remarks>
/// <para>
/// The kernel's <see cref="KernelSchemas::JsonSchemaMetadataManager"/> builds its dispatch table from the
/// property value handlers it is given, so constructing it with none makes every <c language="csharp">[PII]</c> or
/// <c language="csharp">[Encrypted]</c> value pass through in plaintext — silently, because a missing handler is
/// indistinguishable from a value that carries no compliance metadata. The real
/// <see cref="KernelGDPR::PIICompliancePropertyValueHandler"/> and the three <see cref="KernelProtectedValues::ProtectedValueCodec"/>-based
/// <c language="csharp">Encrypted*ValueHandler</c> scopes are all registered here, sharing one <see cref="KernelProtectedValues::ManagedEncryptionKeyProvisioner"/> exactly as
/// production wiring does, so an in-process scenario uses the same protection and release paths as a deployed
/// Chronicle — including the two features using distinct key entries for the same subject.
/// </para>
/// <para>
/// Every collaborator that needs compliance in one scenario shares this instance, because they have to
/// share the <see cref="InMemoryEncryptionKeyStorage"/> behind it: the grain encrypts on append and the
/// event sequences service releases on read, and release needs the key entry created on append. Key entries
/// and erasure fences are scenario-local, but initial key material is reused across the testing process.
/// This preserves observable erasure through the store, not cryptographic destruction of the shared material.
/// The scenario API does not expose erasure.
/// </para>
/// <para>
/// <see cref="InMemoryEncryptionKeyStorage"/> is chosen over the other in-memory store
/// (<c language="csharp">Storage.InMemory</c>'s <c language="csharp">EncryptionKeyStorage</c>) because its <c language="csharp">GetOrAddFor</c> is atomic under
/// its lock — the same get-or-create guarantee the persistent stores give — and it is the one the kernel's
/// own compliance specs exercise.
/// </para>
/// </remarks>
internal sealed class InProcessCompliance
{
    static readonly Lazy<EncryptionKey> _sharedKey = new(KernelCompliance::Encryption.GenerateKeyPair);
    readonly ExpandoObjectConverter _expandoObjectConverter = new(new TypeFormats());

    /// <summary>
    /// Initializes a new instance of the <see cref="InProcessCompliance"/> class.
    /// </summary>
    public InProcessCompliance()
    {
        KeyStorage = new InMemoryEncryptionKeyStorage();
        var encryption = new KernelCompliance::Encryption();
        var provisioner = new KernelProtectedValues::ManagedEncryptionKeyProvisioner(KeyStorage, encryption, GetTestingKey);
        Manager = new KernelSchemas::JsonSchemaMetadataManager(
            new KnownInstancesOf<KernelSchemas::IJsonSchemaMetadataValueHandler>(
            [
                new KernelGDPR::PIICompliancePropertyValueHandler(provisioner, KeyStorage, encryption),
                new KernelProtectedValues::EncryptedSubjectValueHandler(provisioner, KeyStorage, encryption),
                new KernelProtectedValues::EncryptedNamespaceValueHandler(provisioner, KeyStorage, encryption),
                new KernelProtectedValues::EncryptedGlobalValueHandler(provisioner, KeyStorage, encryption)
            ]),
            NullLogger<KernelSchemas::JsonSchemaMetadataManager>.Instance);
    }

    /// <summary>
    /// Gets the <see cref="KernelSchemas::JsonSchemaMetadataManager"/> every collaborator in the scenario shares.
    /// </summary>
    public KernelSchemas::JsonSchemaMetadataManager Manager { get; }

    /// <summary>
    /// Gets the <see cref="IEncryptionKeyStorage"/> holding the per-subject keys for the scenario.
    /// </summary>
    public IEncryptionKeyStorage KeyStorage { get; }

    /// <summary>
    /// Creates the <see cref="KernelEvents::EventCompliance"/> that releases event content on read.
    /// </summary>
    /// <param name="storage">The storage used to resolve effective protection schemas.</param>
    /// <returns>A new <see cref="KernelEvents::EventCompliance"/> over the shared manager.</returns>
    public KernelEvents::EventCompliance CreateEventCompliance(Storage.IStorage storage) => new(Manager, _expandoObjectConverter, new KernelCore::Cratis.Chronicle.EventTypes.EventTypeSchemaCache(storage));

    /// <summary>
    /// Creates the <see cref="KernelReadModels::ReadModelsCompliance"/> that applies and releases read model content.
    /// </summary>
    /// <returns>A new <see cref="KernelReadModels::ReadModelsCompliance"/> over the shared manager.</returns>
    public KernelReadModels::ReadModelsCompliance CreateReadModelsCompliance() => new(Manager, _expandoObjectConverter);

    async Task<EncryptionKey> GetTestingKey(
        KernelConceptsNs::EventStoreName eventStore,
        KernelConceptsNs::EventStoreNamespaceName eventStoreNamespace,
        EncryptionKeyIdentifier identifier)
    {
        // Even a bare deletion leaves a fence. Never restore the shared material to an address that lost its key.
        if (await KeyStorage.GetFenceFor(eventStore, eventStoreNamespace, identifier) is null)
        {
            return _sharedKey.Value;
        }

        // Another write may have provisioned the key while this one waited for the gate.
        var existing = await KeyStorage.TryGetLatestFor(eventStore, eventStoreNamespace, identifier);
        return existing?.Key ?? KernelCompliance::Encryption.GenerateKeyPair();
    }
}
