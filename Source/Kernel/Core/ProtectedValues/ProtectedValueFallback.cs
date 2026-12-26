// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.ProtectedValues;

/// <summary>
/// Releases a value whose recorded owner can be wrong, because a silo that knows only the owner of a top-level property wrote it.
/// </summary>
/// <remarks>
/// The other owner is asked only when the recorded owner still has a key, is not erased, and that key cannot open the value. A value
/// that belongs to an erased subject, or whose erasure cannot be ruled out, is never looked up under somebody else.
/// </remarks>
/// <param name="storage">The managed key storage.</param>
/// <param name="encryption">The encryption implementation.</param>
/// <param name="owner">The key address of the recorded owner.</param>
internal sealed class ProtectedValueFallback(
    IEncryptionKeyStorage storage,
    IEncryption encryption,
    (EventStoreName EventStore, EventStoreNamespaceName Namespace, EncryptionKeyIdentifier Identifier) owner)
{
    /// <summary>
    /// Releases a value under its recorded owner, or under the fallback when it demonstrably belongs to somebody else.
    /// </summary>
    /// <param name="value">The protected value.</param>
    /// <param name="release">The ordinary release under the recorded owner; decides every outcome the fallback does not.</param>
    /// <param name="releaseFallback">The ordinary release under the fallback.</param>
    /// <returns>The released value.</returns>
    public async Task<JsonNode> Release(JsonNode value, Func<Task<JsonNode>> release, Func<Task<JsonNode>> releaseFallback)
    {
        if (!ProtectedValueCodec.TryDecodeCipherText(encryption, value.ToString(), out var encrypted))
        {
            return value;
        }

        using var scope = ReleaseKeys.BeginScope();
        bool belongsToAnother;
        try
        {
            if (await TryRelease(encrypted) is { } released)
            {
                return await ReleaseKeys.Complete(() => released);
            }

            belongsToAnother = await OwnerHasUsableKey();
        }
        catch (EncryptionKeyFenceUnavailable)
        {
            belongsToAnother = false;
        }

        return belongsToAnother ? await releaseFallback() : await release();
    }

    async Task<JsonNode?> TryRelease(byte[] encrypted)
    {
        try
        {
            return await new ProtectedValueRelease(storage, encryption, owner, encrypted).Release();
        }
        catch (Exception failure) when (failure is EncryptionKeyUnwrapFailed or EncryptionKeyUnrecoverable)
        {
            return null;
        }
    }

    async Task<bool> OwnerHasUsableKey() =>
        await ReleaseKeys.GetErasureForRelease(storage, owner.EventStore, owner.Namespace, owner.Identifier) is null &&
        await ReleaseKeys.TryGetPairForRelease(storage, owner) is not null;
}
