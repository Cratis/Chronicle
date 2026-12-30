// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.AzureKeyVault.for_AzureKeyVaultSecrets;

/// <summary>
/// Azure Key Vault in memory.
/// </summary>
public class InMemorySecretVault : ISecretVault
{
    readonly Dictionary<string, string> _secrets = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyDictionary<string, string> Secrets => _secrets;

    public bool RecoverableDeletedSecretHoldsTheName { get; set; }

    public Task<IReadOnlyList<SecretVersionInfo>> ListLive(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<SecretVersionInfo>>([.. _secrets.Keys.Select(_ => new SecretVersionInfo(_, "1", DateTimeOffset.UtcNow, true, null, null, new Dictionary<string, string>(), null))]);

    public Task<IReadOnlySet<string>> ListDeleted(CancellationToken cancellationToken) => Task.FromResult<IReadOnlySet<string>>(new HashSet<string>());

    public Task<IReadOnlyList<SecretVersionInfo>> ListVersions(string name, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<SecretVersionInfo>>([]);

    public Task<SecretValue?> Read(string name, string? version, CancellationToken cancellationToken) =>
        Task.FromResult(_secrets.TryGetValue(name, out var value)
            ? new SecretValue(value, new SecretVersionInfo(name, "1", DateTimeOffset.UtcNow, true, null, null, new Dictionary<string, string>(), null))
            : null);

    public Task<string?> Write(string name, string value, CancellationToken cancellationToken)
    {
        if (RecoverableDeletedSecretHoldsTheName) return Task.FromResult<string?>(null);
        _secrets[name] = value;
        return Task.FromResult<string?>("1");
    }

    public Task<SecretRemoval> Remove(string name, CancellationToken cancellationToken)
    {
        _secrets.Remove(name);
        return Task.FromResult(SecretRemoval.Purged);
    }
}
