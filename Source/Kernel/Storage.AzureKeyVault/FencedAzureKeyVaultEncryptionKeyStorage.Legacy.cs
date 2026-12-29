// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text.Json;
using Azure;
using Azure.Security.KeyVault.Secrets;
using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.Storage.AzureKeyVault;

internal sealed partial class FencedAzureKeyVaultEncryptionKeyStorage
{
    const string DatabaseLifecycleTag = "chronicle-database-lifecycle";
    const string DatabaseVersionTag = "chronicle-database-version";

    static bool IsOlder(EncryptionKeyLegacyImport marker, KeyVaultSecret secret) =>
        marker.SeenVersions.Contains(secret.Properties.Version, StringComparer.Ordinal) || secret.Properties.CreatedOn < marker.CreatedOn;

    /// <summary>
    /// Decide whether the vault only failed to answer. The client reports several failed attempts together.
    /// </summary>
    /// <param name="exception">The failure.</param>
    /// <returns><see langword="true"/> for no response, a timeout, throttling or a server failure.</returns>
    static bool IsTemporary(Exception exception) => exception switch
    {
        RequestFailedException failure => failure.Status is 0 or 408 or 429 or >= 500,
        TaskCanceledException => true,
        AggregateException aggregate => aggregate.InnerExceptions.Count > 0 && aggregate.InnerExceptions.All(IsTemporary),
        _ => false
    };

    /// <summary>
    /// Resolve the secret names. Names that can collide with earlier ones make the vault list its secrets and read the fence first.
    /// </summary>
    /// <param name="eventStore">The event store.</param>
    /// <param name="eventStoreNamespace">The namespace.</param>
    /// <param name="identifier">The key identifier.</param>
    /// <returns>The resolved locations.</returns>
    /// <exception cref="EncryptionKeyStoreNotResponding">The vault did not answer. Any other failure passes through unchanged.</exception>
    async Task<SecretLocations> ResolveLocations(EventStoreName eventStore, EventStoreNamespaceName eventStoreNamespace, EncryptionKeyIdentifier identifier)
    {
        try
        {
            return await legacy.Resolve(eventStore, eventStoreNamespace, identifier);
        }
        catch (Exception exception) when (IsTemporary(exception))
        {
            throw new EncryptionKeyStoreNotResponding(identifier, exception);
        }
    }

    async Task<EncryptionKeyFenceState> ReadState(Address address)
    {
        for (var attempt = 0; attempt < MaximumAttempts; attempt++)
        {
            var observed = await authority.ReadFor(address.EventStore, address.Namespace, address.AuthorityIdentifier);
            var next = observed;
            foreach (var name in new[] { address.Locations.ErasureName, address.Locations.LegacyErasureName }.OfType<string>())
            {
                var secret = await ReadLegacyFence(address, name);
                if (secret is not null) next = Import(address, next, secret);
            }

            if (ReferenceEquals(next, observed)) return observed;
            next = next with { Erasure = next.Erasure with { Version = checked(observed.Erasure.Version + 1) } };
            if (await authority.CompareExchangeFor(address.EventStore, address.Namespace, address.AuthorityIdentifier, observed, next)) return next;
            await Backoff(attempt);
        }

        throw new EncryptionKeyFenceUnavailable(address.Identifier);
    }

    async Task<KeyVaultSecret?> ReadLegacyFence(Address address, string name)
    {
        try
        {
            var secret = await TryRead(name);
            if (secret?.Properties.Enabled == false) throw new EncryptionKeyFenceUnavailable(address.Identifier);
            return secret;
        }
        catch (RequestFailedException exception) when (IsTemporary(exception))
        {
            throw EncryptionKeyFenceUnavailable.Temporarily(address.Identifier, exception);
        }
        catch (Exception exception) when (IsTemporary(exception))
        {
            // Not an unavailable fence: a release that is not strict would return an empty value for it.
            throw new EncryptionKeyStoreNotResponding(address.Identifier, exception);
        }
        catch (RequestFailedException)
        {
            throw new EncryptionKeyFenceUnavailable(address.Identifier);
        }
    }

    EncryptionKeyFenceState Import(Address address, EncryptionKeyFenceState state, KeyVaultSecret secret)
    {
        // Our compatibility writes contain only already-durable state. Reimporting them would make an
        // immediate authorization retry appear stale solely because its best-effort mirror succeeded.
        if (secret.Properties.Tags.TryGetValue(DatabaseVersionTag, out var databaseVersion) &&
            ulong.TryParse(databaseVersion, CultureInfo.InvariantCulture, out var mirroredVersion) && mirroredVersion <= state.Erasure.Version)
        {
            return state;
        }
        var marker = state.LegacyImports.FirstOrDefault(_ => _.Name.Equals(secret.Name, StringComparison.Ordinal));
        var version = secret.Properties.Version;
        if (string.IsNullOrEmpty(version)) throw new EncryptionKeyFenceUnavailable(address.Identifier);
        if (marker is not null && IsOlder(marker, secret)) return state;
        if ((marker?.SeenVersions.Count ?? 0) >= 1024) throw new EncryptionKeyFenceUnavailable(address.Identifier);
        var imported = ParseLegacyFence(address, secret.Value);
        var obsoleteDatabaseClosure = secret.Properties.Tags.TryGetValue(DatabaseLifecycleTag, out var raw) &&
            uint.TryParse(raw, CultureInfo.InvariantCulture, out var lifecycle) && lifecycle < state.Erasure.Lifecycle;
        var closes = !imported.NewKeyAllowed && !obsoleteDatabaseClosure;
        var erasure = state.Erasure with
        {
            ErasedThrough = new(Math.Max(state.Erasure.ErasedThrough.Value, imported.ErasedThrough.Value)),
            ErasedKeyFingerprints = state.Erasure.ErasedKeyFingerprints.Concat(imported.ErasedKeyFingerprints).Distinct(StringComparer.Ordinal).ToArray(),
            NewKeyAllowed = state.Erasure.NewKeyAllowed && !closes,
            ErasedLifecycle = closes ? Math.Max(state.Erasure.ErasedLifecycle, state.Erasure.Lifecycle) : state.Erasure.ErasedLifecycle
        };
        var updated = new EncryptionKeyLegacyImport(
            secret.Name,
            version,
            secret.Properties.CreatedOn,
            closes ? state.Erasure.Lifecycle : null,
            (marker?.SeenVersions ?? []).Append(version).ToArray());
        return state with { Erasure = erasure, LegacyImports = state.LegacyImports.Where(_ => !_.Name.Equals(secret.Name, StringComparison.Ordinal)).Append(updated).ToArray() };
    }

    EncryptionKeyErasure ParseLegacyFence(Address address, string value)
    {
        try
        {
            var data = JsonSerializer.Deserialize<Dictionary<string, string>>(value);
            if (data is null || !data.TryGetValue("erasedThrough", out var through) || !uint.TryParse(through, CultureInfo.InvariantCulture, out var floor))
            {
                throw new EncryptionKeyFenceUnavailable(address.Identifier);
            }

            var fingerprints = data.GetValueOrDefault("erasedKeyFingerprints")?.Split(',', StringSplitOptions.RemoveEmptyEntries) ?? [];
            var allowed = bool.TryParse(data.GetValueOrDefault("newKeyAllowed"), out var parsed) && parsed;
            return new(floor, fingerprints, allowed);
        }
        catch (JsonException)
        {
            throw new EncryptionKeyFenceUnavailable(address.Identifier);
        }
    }

    async Task WriteLegacyBestEffort(Address address, EncryptionKeyErasure fence)
    {
        var value = JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["erasedThrough"] = fence.ErasedThrough.Value.ToString(CultureInfo.InvariantCulture),
            ["erasedKeyFingerprints"] = string.Join(',', fence.ErasedKeyFingerprints),
            ["newKeyAllowed"] = fence.NewKeyAllowed.ToString()
        });
        foreach (var name in new[] { address.Locations.ErasureName, address.Locations.LegacyErasureName }.OfType<string>())
        {
            try
            {
                var secret = new KeyVaultSecret(name, value);
                secret.Properties.Tags[DatabaseLifecycleTag] = fence.Lifecycle.ToString(CultureInfo.InvariantCulture);
                secret.Properties.Tags[DatabaseVersionTag] = fence.Version.ToString(CultureInfo.InvariantCulture);
                await client.SetSecretAsync(secret);
            }
            catch (Exception exception) when (exception is RequestFailedException or HttpRequestException or TaskCanceledException)
            {
                logger.LegacyWriteFailed(exception);
            }
        }
    }
}
