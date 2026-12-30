// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.DependencyInjection;

namespace Cratis.Chronicle.Secrets;

/// <summary>
/// Represents an implementation of <see cref="ISecretResolver"/> over the configured <see cref="ISecretStore"/>.
/// </summary>
/// <param name="store">The <see cref="ISecretStore"/> holding the secrets.</param>
[Singleton]
public class SecretResolver(ISecretStore store) : ISecretResolver
{
    /// <inheritdoc/>
    public async Task<string> Resolve(EventStoreName eventStore, EventStoreNamespaceName? @namespace, string name)
    {
        if (@namespace is { } ns && !string.IsNullOrEmpty(ns.Value) && await store.Get(SecretAddress.ForNamespace(eventStore.Value, ns.Value, name)) is { } fromNamespace)
        {
            return fromNamespace;
        }

        if (await store.Get(SecretAddress.ForEventStore(eventStore.Value, name)) is { } fromEventStore)
        {
            return fromEventStore;
        }

        return await store.Get(SecretAddress.Global(name)) ?? throw new SecretNotFound(name);
    }

    /// <inheritdoc/>
    public async Task<bool> Exists(EventStoreName eventStore, string name) =>
        (await store.List(eventStore.Value)).Any(_ => _.Address.Name == name);
}
