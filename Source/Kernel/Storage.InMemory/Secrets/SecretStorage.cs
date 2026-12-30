// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Storage.Secrets;

namespace Cratis.Chronicle.Storage.InMemory.Secrets;

/// <summary>
/// Represents an in-memory implementation of <see cref="ISecretStorage"/>.
/// </summary>
public sealed class SecretStorage : ISecretStorage
{
    readonly ConcurrentDictionary<string, SecretRecord> _secrets = new();

    /// <inheritdoc/>
    public Task Save(SecretRecord secret)
    {
        _secrets[secret.Id] = secret;
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task<bool> Remove(string eventStore, string @namespace, string name) =>
        Task.FromResult(_secrets.TryRemove(SecretRecord.IdFor(eventStore, @namespace, name), out _));

    /// <inheritdoc/>
    public Task<SecretRecord?> Get(string eventStore, string @namespace, string name) =>
        Task.FromResult(_secrets.GetValueOrDefault(SecretRecord.IdFor(eventStore, @namespace, name)));

    /// <inheritdoc/>
    public Task<IEnumerable<SecretRecord>> GetGlobal() =>
        Task.FromResult<IEnumerable<SecretRecord>>([.. _secrets.Values.Where(_ => _.EventStore.Length == 0)]);

    /// <inheritdoc/>
    public Task<IEnumerable<SecretRecord>> GetForEventStore(string eventStore) =>
        Task.FromResult<IEnumerable<SecretRecord>>([.. _secrets.Values.Where(_ => _.EventStore == eventStore)]);
}
