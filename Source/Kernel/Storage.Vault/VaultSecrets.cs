// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text;
using Cratis.Chronicle.Secrets;

namespace Cratis.Chronicle.Storage.Vault;

/// <summary>
/// Represents an <see cref="ISecretStore"/> that keeps the secrets in HashiCorp Vault, in the KV v2 mount the encryption keys use.
/// </summary>
/// <remarks>
/// <para>
/// Secrets live beneath <c language="csharp">k1/~secrets</c>, a directory that starts with <c language="csharp">~</c> followed by a character that is not a
/// hexadecimal digit, so no encoded event store can be it and it never meets the paths of subject keys:
/// <c language="csharp">global/&lt;name&gt;</c>, <c language="csharp">stores/&lt;event store&gt;/&lt;name&gt;</c> and
/// <c language="csharp">stores/&lt;event store&gt;/~namespaces/&lt;namespace&gt;/&lt;name&gt;</c>. Isolation between event stores is the path.
/// Vault holds the value as it is: its own storage encryption and access policies protect it, so nothing is encrypted with the kernel certificate.
/// </para>
/// </remarks>
/// <param name="store">The <see cref="IVaultSecretStore"/> to talk to Vault through.</param>
/// <param name="timeProvider">The <see cref="TimeProvider"/>.</param>
internal class VaultSecrets(IVaultSecretStore store, TimeProvider timeProvider) : ISecretStore
{
    const string ValueField = "value";
    const string ModifiedField = "modified";
    const string NamespacesDirectory = "~namespaces";
    const string Root = $"{VaultPathSegments.Root}/~secrets";

    /// <inheritdoc/>
    public Task Set(SecretAddress address, string value) =>
        store.Write(PathOf(address), new Dictionary<string, string>
        {
            [ValueField] = value,
            [ModifiedField] = timeProvider.GetUtcNow().ToString("O", CultureInfo.InvariantCulture)
        });

    /// <inheritdoc/>
    public async Task<bool> Remove(SecretAddress address)
    {
        var path = PathOf(address);
        if (await store.Read(path) is null)
        {
            return false;
        }

        await store.Remove(path);
        return true;
    }

    /// <inheritdoc/>
    public async Task<string?> Get(SecretAddress address) =>
        await store.Read(PathOf(address)) is { } secret && secret.Data.TryGetValue(ValueField, out var value) ? value : null;

    /// <inheritdoc/>
    public async Task<IReadOnlyList<SecretEntry>> List(string eventStore)
    {
        var entries = new List<SecretEntry>();
        await AddLeaves(entries, $"{Root}/global", SecretAddress.Global);
        var storeDirectory = $"{Root}/stores/{VaultPathSegments.Encode(eventStore, "event store")}";
        await AddLeaves(entries, storeDirectory, name => SecretAddress.ForEventStore(eventStore, name));
        foreach (var directory in (await store.List($"{storeDirectory}/{NamespacesDirectory}")).Where(_ => _.EndsWith('/')))
        {
            var encoded = directory.TrimEnd('/');
            var @namespace = Decode(encoded);
            await AddLeaves(entries, $"{storeDirectory}/{NamespacesDirectory}/{encoded}", name => SecretAddress.ForNamespace(eventStore, @namespace, name));
        }

        return entries;
    }

    static string Decode(string segment)
    {
        var bytes = new List<byte>();
        for (var i = 0; i < segment.Length; i++)
        {
            if (segment[i] == '~' && i + 2 < segment.Length && byte.TryParse(segment.AsSpan(i + 1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var escaped))
            {
                bytes.Add(escaped);
                i += 2;
            }
            else
            {
                bytes.AddRange(Encoding.UTF8.GetBytes(segment[i].ToString()));
            }
        }

        return Encoding.UTF8.GetString([.. bytes]);
    }

    static string PathOf(SecretAddress address) => address.Scope switch
    {
        SecretScope.Global => $"{Root}/global/{VaultPathSegments.Encode(address.Name, "secret")}",
        SecretScope.EventStore => $"{Root}/stores/{VaultPathSegments.Encode(address.EventStore, "event store")}/{VaultPathSegments.Encode(address.Name, "secret")}",
        _ => $"{Root}/stores/{VaultPathSegments.Encode(address.EventStore, "event store")}/{NamespacesDirectory}/{VaultPathSegments.Encode(address.Namespace, "namespace")}/{VaultPathSegments.Encode(address.Name, "secret")}"
    };

    async Task AddLeaves(List<SecretEntry> entries, string directory, Func<string, SecretAddress> addressOf)
    {
        foreach (var leaf in (await store.List(directory)).Where(_ => !_.EndsWith('/')))
        {
            var name = Decode(leaf);
            var modified = await store.Read($"{directory}/{leaf}") is { } secret &&
                secret.Data.TryGetValue(ModifiedField, out var text) &&
                DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var parsed)
                    ? parsed
                    : DateTimeOffset.MinValue;
            entries.Add(new SecretEntry(addressOf(name), modified));
        }
    }
}
