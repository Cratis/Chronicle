// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.ProtectedValues;

/// <summary>
/// The apply/release mechanics every plain-confidentiality <c language="csharp">[Encrypted]</c> value handler uses,
/// regardless of scope. What varies per scope is only <em>which</em> <see cref="EncryptionKeyIdentifier"/> - and,
/// for <c language="csharp">EncryptionScope.Global</c>, which <see cref="EventStoreName"/>/<see cref="EventStoreNamespaceName"/>
/// - it is provisioned and looked up under; see <see cref="EncryptedSubjectValueHandler"/>,
/// <see cref="EncryptedNamespaceValueHandler"/> and <see cref="EncryptedGlobalValueHandler"/>.
/// </summary>
static class EncryptedValueOperations
{
    /// <summary>
    /// Encrypt a value under the given key identity, provisioning the key on first use.
    /// </summary>
    /// <param name="provisioner">The managed key provisioner.</param>
    /// <param name="encryption">The encryption implementation.</param>
    /// <param name="eventStore">The event store.</param>
    /// <param name="eventStoreNamespace">The namespace.</param>
    /// <param name="keyIdentifier">The key identifier.</param>
    /// <param name="value">The plaintext value.</param>
    /// <returns>The encrypted value.</returns>
    public static async Task<JsonNode> Apply(
        IManagedEncryptionKeyProvisioner provisioner,
        IEncryption encryption,
        EventStoreName eventStore,
        EventStoreNamespaceName eventStoreNamespace,
        EncryptionKeyIdentifier keyIdentifier,
        JsonNode value) => (await Apply(provisioner, encryption, eventStore, eventStoreNamespace, keyIdentifier, value, ProtectionKind.EncryptedSubject)).Value;

    /// <summary>
    /// Encrypt a value under the given key identity, reporting its key and revision.
    /// </summary>
    /// <param name="provisioner"><see cref="IManagedEncryptionKeyProvisioner"/> used to provision the key.</param>
    /// <param name="encryption"><see cref="IEncryption"/> for performing the encryption.</param>
    /// <param name="eventStore">The <see cref="EventStoreName"/> to provision the key under.</param>
    /// <param name="eventStoreNamespace">The <see cref="EventStoreNamespaceName"/> to provision the key under.</param>
    /// <param name="keyIdentifier">The <see cref="EncryptionKeyIdentifier"/> to provision and encrypt under.</param>
    /// <param name="value">The <see cref="JsonNode"/> to encrypt.</param>
    /// <param name="kind">The protection kind.</param>
    /// <returns>The encrypted value and the exact key used.</returns>
    public static async Task<(JsonNode Value, EncryptionKeyUse? Key)> Apply(
        IManagedEncryptionKeyProvisioner provisioner,
        IEncryption encryption,
        EventStoreName eventStore,
        EventStoreNamespaceName eventStoreNamespace,
        EncryptionKeyIdentifier keyIdentifier,
        JsonNode value,
        ProtectionKind kind)
    {
        var pair = await provisioner.EnsureKeyWithRevisionFor(eventStore, eventStoreNamespace, keyIdentifier);
        return (ProtectedValueCodec.Encrypt(encryption, pair.Key, value, pair.Revision, new(eventStore, eventStoreNamespace, keyIdentifier)), new(kind, keyIdentifier, pair.Key, pair.Revision));
    }

    /// <summary>
    /// Releases a confidentiality value with an explicit status, never treating a missing key as erasure.
    /// </summary>
    /// <param name="encryptionKeyStore">The key storage.</param>
    /// <param name="encryption">The encryption implementation.</param>
    /// <param name="eventStore">The event store.</param>
    /// <param name="eventStoreNamespace">The namespace.</param>
    /// <param name="keyIdentifier">The confidentiality key identifier.</param>
    /// <param name="value">The value to release.</param>
    /// <returns>The plain or decrypted value with its status.</returns>
    /// <exception cref="MissingEncryptionKey">The confidentiality key is missing.</exception>
    public static async Task<ReleasedProtectedValue> ReleaseWithStatus(
        IEncryptionKeyStorage encryptionKeyStore,
        IEncryption encryption,
        EventStoreName eventStore,
        EventStoreNamespaceName eventStoreNamespace,
        EncryptionKeyIdentifier keyIdentifier,
        JsonNode value)
    {
        if (!ProtectedValueCodec.TryDecodeCipherText(encryption, value.ToString(), out var encrypted))
        {
            return new(value, ProtectedValueReleaseStatus.Plain);
        }

        VerifySignedIdentity(encrypted, new(eventStore, eventStoreNamespace, keyIdentifier));
        using var scope = ReleaseKeys.BeginScope();
        var released = await new ProtectedValueRelease(encryptionKeyStore, encryption, (eventStore, eventStoreNamespace, keyIdentifier), encrypted).Release()
            ?? throw new MissingEncryptionKey(keyIdentifier);
        return await ReleaseKeys.Complete(() => new ReleasedProtectedValue(released, ProtectedValueReleaseStatus.Decrypted));
    }

    /// <summary>
    /// Decrypt a value that was encrypted under the given key identity.
    /// </summary>
    /// <param name="encryptionKeyStore"><see cref="IEncryptionKeyStorage"/> to use for looking up the key.</param>
    /// <param name="encryption"><see cref="IEncryption"/> for performing the decryption.</param>
    /// <param name="eventStore">The <see cref="EventStoreName"/> the key was provisioned under.</param>
    /// <param name="eventStoreNamespace">The <see cref="EventStoreNamespaceName"/> the key was provisioned under.</param>
    /// <param name="keyIdentifier">The <see cref="EncryptionKeyIdentifier"/> the value was encrypted under.</param>
    /// <param name="value">The <see cref="JsonNode"/> to decrypt.</param>
    /// <param name="strict">Whether a missing key must fail instead of returning an empty value.</param>
    /// <returns>The decrypted <see cref="JsonNode"/>.</returns>
    /// <exception cref="MissingEncryptionKey">Strict release cannot find the confidentiality key.</exception>
    public static async Task<JsonNode> Release(
        IEncryptionKeyStorage encryptionKeyStore,
        IEncryption encryption,
        EventStoreName eventStore,
        EventStoreNamespaceName eventStoreNamespace,
        EncryptionKeyIdentifier keyIdentifier,
        JsonNode value,
        bool strict = false)
        => (await ReleaseReportingBlankedValue(encryptionKeyStore, encryption, eventStore, eventStoreNamespace, keyIdentifier, value, strict)).Value;

    /// <summary>
    /// Decrypts a value and reports whether it was replaced by an empty value.
    /// </summary>
    /// <param name="encryptionKeyStore">The <see cref="IEncryptionKeyStorage"/> to look up the key in.</param>
    /// <param name="encryption">The <see cref="IEncryption"/> to decrypt with.</param>
    /// <param name="eventStore">The <see cref="EventStoreName"/> the key was provisioned under.</param>
    /// <param name="eventStoreNamespace">The <see cref="EventStoreNamespaceName"/> the key was provisioned under.</param>
    /// <param name="keyIdentifier">The <see cref="EncryptionKeyIdentifier"/> the value was encrypted under.</param>
    /// <param name="value">The <see cref="JsonNode"/> to decrypt.</param>
    /// <param name="strict">Whether a missing key must fail instead of returning an empty value.</param>
    /// <param name="emptyOnUnavailable">Whether an unavailable erasure fence is treated as an empty value in a non-strict release.</param>
    /// <returns>The decrypted value and whether it was blanked.</returns>
    /// <exception cref="MissingEncryptionKey">Strict release cannot find the confidentiality key.</exception>
    internal static async Task<(JsonNode Value, bool Blanked)> ReleaseReportingBlankedValue(
        IEncryptionKeyStorage encryptionKeyStore,
        IEncryption encryption,
        EventStoreName eventStore,
        EventStoreNamespaceName eventStoreNamespace,
        EncryptionKeyIdentifier keyIdentifier,
        JsonNode value,
        bool strict = false,
        bool emptyOnUnavailable = true)
    {
        // A value carrying none of this encryption's shape was never protected under this key - display-only
        // resolution, or data written before the property was marked - so releasing it is a pass-through rather
        // than an error.
        if (!ProtectedValueCodec.TryDecodeCipherText(encryption, value.ToString(), out var encrypted))
        {
            return (value, false);
        }

        if (strict) VerifySignedIdentity(encrypted, new(eventStore, eventStoreNamespace, keyIdentifier));
        using var scope = ReleaseKeys.BeginScope();
        var release = new ProtectedValueRelease(encryptionKeyStore, encryption, (eventStore, eventStoreNamespace, keyIdentifier), encrypted);
        var released = !strict && emptyOnUnavailable ? await release.ReleaseOrEmpty() : await release.Release();

        // Unlike PII, an [Encrypted] key is never deleted, so a missing key here is not an erasure outcome - it
        // means the value was encrypted by a process this store has no record of (a restored backup pointed at a
        // different key store, for example). Surfacing it as empty rather than throwing keeps a query over the
        // rest of the document working, exactly as the PII path already does for its own missing-key case.
        if (released is null)
        {
            if (strict)
            {
                throw new MissingEncryptionKey(keyIdentifier);
            }

            return (JsonValue.Create(string.Empty), true);
        }

        return await ReleaseKeys.Complete(() => (released, false));
    }

    static void VerifySignedIdentity(byte[] encrypted, ProtectedValueAddress address)
    {
        if (ErasedValueClassifier.Handles(encrypted))
        {
            EnvelopeSigning.Verify(EncryptionEnvelope.Read(encrypted), address);
        }
    }
}
