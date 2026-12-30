// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Secrets.given;

/// <summary>
/// An <see cref="ISecretStore"/> in memory, for specs of what uses secrets.
/// </summary>
public class InMemorySecretStore : ISecretStore
{
    readonly Dictionary<SecretAddress, (string Value, DateTimeOffset Modified)> _secrets = [];

    public Exception? FailWith { get; set; }

    public Task Set(SecretAddress address, string value)
    {
        _secrets[address] = (value, DateTimeOffset.UtcNow);
        return Task.CompletedTask;
    }

    public Task<bool> Remove(SecretAddress address) => Task.FromResult(_secrets.Remove(address));

    public Task<string?> Get(SecretAddress address)
    {
        if (FailWith is not null) throw FailWith;
        return Task.FromResult(_secrets.TryGetValue(address, out var found) ? found.Value : null);
    }

    public Task<IReadOnlyList<SecretEntry>> List(string eventStore) =>
        Task.FromResult<IReadOnlyList<SecretEntry>>([.. _secrets
            .Where(_ => _.Key.EventStore.Length == 0 || _.Key.EventStore == eventStore)
            .Select(_ => new SecretEntry(_.Key, _.Value.Modified))]);
}
