// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

extern alias KernelConcepts;
extern alias KernelCore;

using System.Security.Cryptography;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Compliance;
using Cratis.Types;
using KernelCompliance = KernelCore::Cratis.Chronicle.Compliance;
using KernelEvents = KernelCore::Cratis.Chronicle.Events;
using KernelGDPR = KernelCore::Cratis.Chronicle.Compliance.GDPR;
using KernelMigrations = KernelCore::Cratis.Chronicle.EventSequences.Migrations;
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
/// and erasure fences are scenario-local. Each new key entry gets its own wrapping key, so a key from
/// another subject or scenario cannot decrypt ciphertext from an erased entry. The scenario API does not expose erasure.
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
    const int TestingKeySize = 1024;
    readonly ExpandoObjectConverter _expandoObjectConverter = new(new TypeFormats());

    /// <summary>
    /// Initializes a new instance of the <see cref="InProcessCompliance"/> class.
    /// </summary>
    public InProcessCompliance()
    {
        KeyStorage = new InMemoryEncryptionKeyStorage();
        var encryption = new KernelCompliance::Encryption();
        var provisioner = new KernelProtectedValues::ManagedEncryptionKeyProvisioner(KeyStorage, encryption, GenerateTestingKey);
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
    /// Creates the <see cref="KernelEvents::EventGenerationRelease"/> that releases events for reducers with pinned generations.
    /// </summary>
    /// <param name="storage">The storage used to resolve event types and their migrations.</param>
    /// <returns>A new <see cref="KernelEvents::EventGenerationRelease"/> over the shared manager.</returns>
    public KernelEvents::EventGenerationRelease CreateEventGenerationRelease(Storage.IStorage storage) => new(
        storage,
        CreateEventCompliance(storage),
        new KernelMigrations::EventTypeMigrations(storage, _expandoObjectConverter),
        Manager,
        _expandoObjectConverter,
        new KernelCore::Cratis.Chronicle.EventTypes.EventTypeSchemaCache(storage));

    /// <summary>
    /// Creates the <see cref="KernelReadModels::ReadModelsCompliance"/> that applies and releases read model content.
    /// </summary>
    /// <returns>A new <see cref="KernelReadModels::ReadModelsCompliance"/> over the shared manager.</returns>
    public KernelReadModels::ReadModelsCompliance CreateReadModelsCompliance() => new(Manager, _expandoObjectConverter);

    static EncryptionKey GenerateTestingKey()
    {
        // Test-only RSA-1024 generates faster and OAEP-SHA256 still fits the 32-byte data key (62 bytes available).
        using var rsa = RSA.Create(TestingKeySize);
        return new(rsa.ExportRSAPublicKey(), rsa.ExportRSAPrivateKey());
    }
}
