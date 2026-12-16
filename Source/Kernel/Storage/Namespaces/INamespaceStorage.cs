// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Subjects;
using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Storage.Namespaces;

/// <summary>
/// Defines the storage for namespaces.
/// </summary>
public interface INamespaceStorage
{
    /// <summary>
    /// Ensures that a namespace exists.
    /// </summary>
    /// <param name="name">Name of namespace.</param>
    /// <returns>Awaitable task.</returns>
    Task Ensure(EventStoreNamespaceName name);

    /// <summary>
    /// Checks for a persisted listing with the exact, case-sensitive name, ignoring lifecycle admission.
    /// Unlike <see cref="GetAll"/> and <see cref="ObserveAll"/>, this can find a listing for a closed namespace.
    /// </summary>
    /// <param name="name">The stored namespace name.</param>
    /// <returns>Whether the listing is present.</returns>
    /// <remarks>
    /// The default reports the listing as present, so operator reconciliation of a listing deletion is refused as
    /// unverified rather than accepted on missing evidence. It cannot be derived from <see cref="GetAll"/>, which
    /// hides listings under recovery. Storage providers should override it with an exact read.
    /// </remarks>
    Task<bool> IsListed(EventStoreNamespaceName name) => Task.FromResult(true);

    /// <summary>
    /// Retrieves all namespace states.
    /// </summary>
    /// <returns>An asynchronous operation that returns a collection of NamespaceState objects.</returns>
    Task<IEnumerable<NamespaceState>> GetAll();

    /// <summary>Reads the stored inventory without creating or migrating storage.</summary>
    /// <returns>The entries already stored.</returns>
    Task<IEnumerable<NamespaceState>> GetAllWithoutProvisioning() => GetAll();

    /// <summary>
    /// Creates a new namespace state.
    /// </summary>
    /// <param name="name">The name of the namespace.</param>
    /// <param name="created">The time it was created.</param>
    /// <returns>An asynchronous operation.</returns>
    Task Create(EventStoreNamespaceName name, DateTimeOffset created);

    /// <summary>
    /// Deletes a namespace state.
    /// </summary>
    /// <param name="name">The name of the namespace to delete.</param>
    /// <returns>An asynchronous operation.</returns>
    Task Delete(EventStoreNamespaceName name);

    /// <summary>
    /// Observes all namespaces.
    /// </summary>
    /// <returns>Subject with all namespaces.</returns>
    ISubject<IEnumerable<NamespaceState>> ObserveAll();
}
