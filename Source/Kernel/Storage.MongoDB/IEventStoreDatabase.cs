// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Defines the common database for event store that goes across all namespaces within an event store.
/// </summary>
public interface IEventStoreDatabase
{
    /// <summary>
    /// Gets a <see cref="IMongoCollection{T}"/> for a specific type of document.
    /// </summary>
    /// <param name="collectionName">Optional name of collection.</param>
    /// <typeparam name="T">Type of document.</typeparam>
    /// <returns><see cref="IMongoCollection{T}"/> instance.</returns>
    IMongoCollection<T> GetCollection<T>(string? collectionName = null);

    /// <summary>
    /// Get the <see cref="IEventStoreNamespaceDatabase"/> for a specific <see cref="EventStoreNamespaceName"/>.
    /// </summary>
    /// <param name="namespace"><see cref="EventStoreNamespaceName"/> to get for.</param>
    /// <returns>The <see cref="IEventStoreNamespaceDatabase"/> instance.</returns>
    IEventStoreNamespaceDatabase GetNamespaceDatabase(EventStoreNamespaceName @namespace);

    /// <summary>Gets the current physical scope, or null for legacy naming.</summary>
    /// <param name="name">The logical namespace.</param>
    /// <returns>The stored or derived physical scope.</returns>
    string? ResolveStorageName(EventStoreNamespaceName name) => null;

    /// <summary>Runs an operation against the physical location recorded in a checkpoint.</summary>
    /// <typeparam name="T">The result type.</typeparam>
    /// <param name="checkpoint">The pinned lifecycle.</param>
    /// <param name="operation">The operation to run.</param>
    /// <returns>The result of the operation.</returns>
    Task<T> AtCheckpoint<T>(NamespaceLifecycle checkpoint, Func<IEventStoreNamespaceDatabase, Task<T>> operation) =>
        operation(GetNamespaceDatabase(checkpoint.Namespace));

    /// <summary>Gets an authoritative inventory on the target used for namespace routing.</summary>
    /// <param name="name">The logical namespace to route.</param>
    /// <returns>The names, or null when separation is not supported by this route.</returns>
    Task<IReadOnlyList<string>?> GetNamespaceDatabaseInventory(EventStoreNamespaceName name) => Task.FromResult<IReadOnlyList<string>?>(null);

    /// <summary>Composes a database name for a candidate including room for the longest canonical scope.</summary>
    /// <param name="candidate">The proposed physical namespace.</param>
    /// <returns>The composed name, or null when it will not fit.</returns>
    string? ComposedCandidate(EventStoreNamespaceName candidate) => null;

    /// <summary>Forgets the cached database handles for a removed namespace.</summary>
    /// <param name="namespace">The removed namespace.</param>
    void ForgetNamespace(EventStoreNamespaceName @namespace)
    {
    }
}
