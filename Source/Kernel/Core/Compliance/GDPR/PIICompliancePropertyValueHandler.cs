// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.ExceptionServices;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.ProtectedValues;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Compliance;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Compliance.GDPR;

/// <summary>
/// Represents a <see cref="IJsonSchemaMetadataValueHandler"/> for handling PII.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="PIICompliancePropertyValueHandler"/>.
/// </remarks>
/// <param name="provisioner"><see cref="IManagedEncryptionKeyProvisioner"/> used to provision the subject's key.</param>
/// <param name="encryptionKeyStore"><see cref="IEncryptionKeyStorage"/> to use for keys.</param>
/// <param name="encryption"><see cref="IEncryption"/> for performing encryption/decryption.</param>
/// <param name="logger">The logger for unrecoverable values released after subject erasure.</param>
public class PIICompliancePropertyValueHandler(
    IManagedEncryptionKeyProvisioner provisioner,
    IEncryptionKeyStorage encryptionKeyStore,
    IEncryption encryption,
    ILogger<PIICompliancePropertyValueHandler> logger) : IJsonSchemaMetadataValueHandler
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PIICompliancePropertyValueHandler"/> class without logging.
    /// </summary>
    /// <param name="provisioner">The subject key provisioner.</param>
    /// <param name="encryptionKeyStore">The encryption key store.</param>
    /// <param name="encryption">The encryption implementation.</param>
    public PIICompliancePropertyValueHandler(IManagedEncryptionKeyProvisioner provisioner, IEncryptionKeyStorage encryptionKeyStore, IEncryption encryption)
        : this(provisioner, encryptionKeyStore, encryption, NullLogger<PIICompliancePropertyValueHandler>.Instance)
    {
    }

    /// <inheritdoc/>
    public SchemaMetadataCategory Category => SchemaMetadataCategory.Compliance;

    /// <inheritdoc/>
    public SchemaMetadataTypeName Type => ComplianceMetadataType.PII.Value;

    /// <inheritdoc/>
    public bool SupportsTypedValues => encryption.SupportsTypedValues;

    /// <inheritdoc/>
    /// <exception cref="PIIIdentifierIsReserved">The identifier is reserved for confidentiality keys.</exception>
    public async Task<JsonNode> Apply(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, string identifier, JsonNode value) =>
        (await ApplyReportingKey(eventStore, eventStoreNamespace, identifier, value)).Value;

    /// <inheritdoc/>
    public ProtectionKeyLocation KeyLocationFor(string identifier) => new(ProtectionKind.Pii, identifier);

    /// <inheritdoc/>
    public async Task<(JsonNode Value, EncryptionKeyUse? Key)> ApplyReportingKey(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, string identifier, JsonNode value)
    {
        if (EncryptedValueKeyIdentifiers.IsEncryptedValueIdentifier(identifier))
        {
            throw new PIIIdentifierIsReserved(identifier);
        }

        var pair = await provisioner.EnsureKeyWithRevisionFor(eventStore, eventStoreNamespace, identifier);
        return (ProtectedValueCodec.Encrypt(encryption, pair.Key, value, pair.Revision, new(eventStore, eventStoreNamespace, identifier)), new(ProtectionKind.Pii, identifier, pair.Key, pair.Revision));
    }

    /// <inheritdoc/>
    public Task<JsonNode?> TryRelease(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, string identifier, JsonNode value) =>
        PreserveUnwrapFailure(() => ProtectedValueCodec.TryRelease(encryptionKeyStore, encryption, eventStore, eventStoreNamespace, identifier, value));

    /// <inheritdoc/>
    public async Task<ReleasedProtectedValue> ReleaseWithStatus(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, string identifier, JsonNode value)
    {
        if (!ProtectedValueCodec.TryDecodeCipherText(encryption, value.ToString(), out var encrypted))
        {
            return new(value, ProtectedValueReleaseStatus.Plain);
        }

        using var scope = ReleaseKeys.BeginScope();
        if (ErasedValueClassifier.Handles(encrypted))
        {
            var classified = await ErasedValueClassifier.Classify(encryptionKeyStore, encryption, (eventStore, eventStoreNamespace, identifier), encrypted, value);
            if (classified.Status == ProtectedValueReleaseStatus.Erased)
            {
                return classified;
            }

            return await ReleaseKeys.Complete(() => classified);
        }

        try
        {
            var released = await ReleaseEncrypted((eventStore, eventStoreNamespace, identifier), encrypted, false);
            if (released is null)
            {
                return await ReleaseMissingKeyWithStatus(eventStore, eventStoreNamespace, identifier, value);
            }

            return await ReleaseKeys.Complete(() => new ReleasedProtectedValue(released, ProtectedValueReleaseStatus.Decrypted));
        }
        catch (EncryptionKeyUnwrapFailed failure)
        {
            if (await HasRecordedErasure(eventStore, eventStoreNamespace, identifier))
            {
                logger.UnrecoverableValueAfterErasure(failure.InnerException?.GetType().Name ?? failure.GetType().Name);
                return new(value, ProtectedValueReleaseStatus.Erased);
            }

            throw;
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Ciphertext that cannot be unwrapped with the current key is unrecoverable either way. For a subject
    /// with recorded erasure, the overwhelmingly likely cause is pre-erasure ciphertext; permanently failing
    /// the stored-event migration would block every later event of the type. Only strict release treats such
    /// unwrap failures as erased. Key-storage failures and authenticated-payload corruption still propagate.
    /// A value that carries a signed managed-key identity is not subject to that rule: it is erased only when its
    /// signatures verify at this address and the fence records its key, and any other failure propagates (#4619).
    /// </remarks>
    public async Task<JsonNode> ReleaseStrict(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, string identifier, JsonNode value)
    {
        var released = await ReleaseWithStatus(eventStore, eventStoreNamespace, identifier, value);
        return released.Status == ProtectedValueReleaseStatus.Erased ? JsonValue.Create(string.Empty) : released.Value;
    }

    /// <inheritdoc/>
    public Task<(JsonNode Value, bool IsErased)> ReleaseReportingErasure(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, string identifier, JsonNode value) =>
        StoredFutureReleaseScope.IsActive
            ? ReleaseReportingVerifiedErasure(eventStore, eventStoreNamespace, identifier, value)
            : ReleaseValue(value, encrypted => ReleaseEncrypted((eventStore, eventStoreNamespace, identifier), encrypted, false), async () => await ReleaseKeys.GetErasureForRelease(encryptionKeyStore, eventStore, eventStoreNamespace, identifier) is not null);

    /// <inheritdoc/>
    public async Task<JsonNode> Release(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, string identifier, JsonNode value) =>
        (await ReleaseValue(value, encrypted => ReleaseEncrypted((eventStore, eventStoreNamespace, identifier), encrypted, true), () => Task.FromResult(false))).Value;

    /// <inheritdoc/>
    public Task<JsonNode> ReleaseWithFallback(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, string identifier, string fallbackIdentifier, JsonNode value) =>
        identifier == fallbackIdentifier
            ? Release(eventStore, eventStoreNamespace, identifier, value)
            : new ProtectedValueFallback(encryptionKeyStore, encryption, (eventStore, eventStoreNamespace, identifier)).Release(
                value,
                () => Release(eventStore, eventStoreNamespace, identifier, value),
                () => Release(eventStore, eventStoreNamespace, fallbackIdentifier, value));

    static async Task<JsonNode?> PreserveUnwrapFailure(Func<Task<JsonNode?>> release)
    {
        try
        {
            return await release();
        }
        catch (EncryptionKeyUnrecoverable failure) when (failure.InnerException is EncryptionKeyUnwrapFailed original)
        {
            // Preserve diagnostic classification without changing the caller-visible exception or its cause.
            original.UnrecoverableAttempts = failure.AttemptedRevisions;
            ExceptionDispatchInfo.Throw(original);
            throw;
        }
    }

    async Task<(JsonNode Value, bool IsErased)> ReleaseReportingVerifiedErasure(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, string identifier, JsonNode value)
    {
        var released = await ReleaseWithStatus(eventStore, eventStoreNamespace, identifier, value);
        return released.Status == ProtectedValueReleaseStatus.Erased
            ? (JsonValue.Create(string.Empty), true)
            : (released.Value, false);
    }

    Task<JsonNode?> ReleaseEncrypted((EventStoreName Store, EventStoreNamespaceName Namespace, EncryptionKeyIdentifier Identifier) address, byte[] encrypted, bool emptyOnUnavailable)
    {
        var release = new ProtectedValueRelease(encryptionKeyStore, encryption, address, encrypted);
        return PreserveUnwrapFailure(async () => emptyOnUnavailable ? await release.ReleaseOrEmpty() : await release.Release());
    }

    async Task<(JsonNode Value, bool IsErased)> ReleaseValue(JsonNode value, Func<byte[], Task<JsonNode?>> release, Func<Task<bool>> onMissingKey)
    {
        // Only a value this encryption produced can be released. One that carries none of its shape was never
        // encrypted under this subject — it is resolved in memory at the query edge for display, or it predates
        // the property being marked [PII]. Releasing it is a no-op, so pass it through: blanking it would be
        // silent data loss indistinguishable from erasure, and throwing would fail an entire query over a
        // single property.
        //
        // Asked before the key, because whether the subject holds a key answers "can this be decrypted" and the
        // question here is "was this ever encrypted". A key is only ever minted for a subject that encrypts
        // something at rest, so a read model keyed by a hash, a cluster identifier or any other computed identity
        // has none — and its display-only values were being emptied on every read. Erasure is unaffected:
        // IsEncrypted takes no key, so a genuinely encrypted value whose key has been shredded still answers yes
        // here, still falls through to the key lookup, and still blanks.
        if (!ProtectedValueCodec.TryDecodeCipherText(encryption, value.ToString(), out var encrypted))
        {
            return (value, false);
        }

        using var scope = ReleaseKeys.BeginScope();
        var released = await release(encrypted);

        // When the encryption key has been deleted (GDPR right-to-erasure / crypto-shredding),
        // the PII is permanently unreadable. Surface it as empty rather than throwing so that
        // queries and read models for an erased subject keep working instead of crashing.
        if (released is null)
        {
            var isErased = await onMissingKey();
            return (JsonValue.Create(string.Empty), isErased);
        }

        return await ReleaseKeys.Complete(() => (released, false));
    }

    /// <summary>
    /// Confirms whether the original subject has a recorded erasure.
    /// </summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="eventStoreNamespace">The namespace.</param>
    /// <param name="identifier">The original subject.</param>
    /// <returns>Whether an erasure record exists.</returns>
    async Task<bool> HasRecordedErasure(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, string identifier) =>
        await ReleaseKeys.GetErasureForRelease(encryptionKeyStore, eventStore, eventStoreNamespace, identifier) is not null;

    /// <summary>
    /// Distinguishes an erased subject from an unexpectedly missing key without replacing ciphertext.
    /// </summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="eventStoreNamespace">The namespace.</param>
    /// <param name="identifier">The original subject.</param>
    /// <param name="value">The original ciphertext.</param>
    /// <returns>The ciphertext with erased status.</returns>
    /// <exception cref="MissingEncryptionKey">The key is missing without an erasure record.</exception>
    async Task<ReleasedProtectedValue> ReleaseMissingKeyWithStatus(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, string identifier, JsonNode value) =>
        await HasRecordedErasure(eventStore, eventStoreNamespace, identifier)
            ? new(value, ProtectedValueReleaseStatus.Erased)
            : throw new MissingEncryptionKey(identifier);
}
