// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Cratis.Chronicle.Secrets;

namespace Cratis.Chronicle.Storage.AzureKeyVault;

/// <summary>
/// Represents an <see cref="ISecretStore"/> that keeps the secrets in Azure Key Vault.
/// </summary>
/// <remarks>
/// <para>
/// A secret name in Azure Key Vault is limited to letters, digits and hyphens, so the name of a Chronicle secret cannot be the vault name.
/// The vault name is <c language="csharp">chronicle-s1-&lt;scope&gt;-&lt;digest&gt;</c>, where the scope is <c language="csharp">global</c> or a digest of the event store,
/// which is what keeps event stores apart and lets one event store's secrets be listed by prefix. The digest covers the namespace and the name.
/// The value of the vault secret is a small JSON document holding the address and the value, so the address can be listed again and is
/// checked when the secret is read. Key Vault protects the value itself, so nothing is encrypted with the kernel certificate.
/// </para>
/// </remarks>
/// <param name="vault">The <see cref="ISecretVault"/> to talk to Key Vault through.</param>
/// <param name="timeProvider">The <see cref="TimeProvider"/>.</param>
internal class AzureKeyVaultSecrets(ISecretVault vault, TimeProvider timeProvider) : ISecretStore
{
    const string Prefix = "chronicle-s1-";
    const string GlobalScope = "global";

    /// <inheritdoc/>
    public async Task Set(SecretAddress address, string value)
    {
        var document = JsonSerializer.Serialize(new Stored(address.EventStore, address.Namespace, address.Name, value, timeProvider.GetUtcNow()));
        if (await vault.Write(NameOf(address), document, CancellationToken.None) is null)
        {
            throw new InvalidOperationException($"The secret '{address.Name}' could not be written to Azure Key Vault because a deleted secret of the same name is still recoverable. Recover or purge it first.");
        }
    }

    /// <inheritdoc/>
    public async Task<bool> Remove(SecretAddress address)
    {
        var name = NameOf(address);
        if (await vault.Read(name, null, CancellationToken.None) is null)
        {
            return false;
        }

        await vault.Remove(name, CancellationToken.None);
        return true;
    }

    /// <inheritdoc/>
    public async Task<string?> Get(SecretAddress address) =>
        await vault.Read(NameOf(address), null, CancellationToken.None) is { } secret && Parse(secret.Value) is { } stored && stored.Matches(address)
            ? stored.Value
            : null;

    /// <inheritdoc/>
    public async Task<IReadOnlyList<SecretEntry>> List(string eventStore)
    {
        var live = await vault.ListLive(CancellationToken.None);
        var global = $"{Prefix}{GlobalScope}-";
        var own = $"{Prefix}{ScopeOf(eventStore)}-";
        var entries = new List<SecretEntry>();
        foreach (var info in live.Where(_ => _.Name.StartsWith(global, StringComparison.Ordinal) || _.Name.StartsWith(own, StringComparison.Ordinal)))
        {
            if (await vault.Read(info.Name, null, CancellationToken.None) is { } secret && Parse(secret.Value) is { } stored)
            {
                entries.Add(new SecretEntry(new SecretAddress(stored.EventStore, stored.Namespace, stored.Name), stored.Modified));
            }
        }

        return entries;
    }

    static string NameOf(SecretAddress address)
    {
        var scope = address.Scope == SecretScope.Global ? GlobalScope : ScopeOf(address.EventStore);
        return $"{Prefix}{scope}-{Digest($"{address.EventStore}\u0000{address.Namespace}\u0000{address.Name}")}";
    }

    static string ScopeOf(string eventStore) => Digest(eventStore)[..16];

    static string Digest(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..48];

    static Stored? Parse(string document)
    {
        try
        {
            return JsonSerializer.Deserialize<Stored>(document);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    sealed record Stored(string EventStore, string Namespace, string Name, string Value, DateTimeOffset Modified)
    {
        public bool Matches(SecretAddress address) => EventStore == address.EventStore && Namespace == address.Namespace && Name == address.Name;

        public override string ToString() => $"Stored {{ Name = {Name} }}";
    }
}
