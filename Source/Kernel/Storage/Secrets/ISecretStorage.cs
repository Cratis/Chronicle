// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Secrets;

/// <summary>
/// Defines the storage of the default secret backend: the configured database holds the secrets, already encrypted.
/// </summary>
/// <remarks>
/// Isolation between event stores is by the scope that is part of the key of every record, not by the encryption certificate.
/// </remarks>
public interface ISecretStorage
{
    /// <summary>
    /// Saves a secret, replacing the one of the same scope and name.
    /// </summary>
    /// <param name="secret">The <see cref="SecretRecord"/>.</param>
    /// <returns>Awaitable task.</returns>
    Task Save(SecretRecord secret);

    /// <summary>
    /// Removes a secret.
    /// </summary>
    /// <param name="eventStore">The event store, empty for a global secret.</param>
    /// <param name="namespace">The namespace, empty for a global or an event store secret.</param>
    /// <param name="name">The name of the secret.</param>
    /// <returns>True if the secret existed; false otherwise.</returns>
    Task<bool> Remove(string eventStore, string @namespace, string name);

    /// <summary>
    /// Gets one secret of an exact scope.
    /// </summary>
    /// <param name="eventStore">The event store, empty for a global secret.</param>
    /// <param name="namespace">The namespace, empty for a global or an event store secret.</param>
    /// <param name="name">The name of the secret.</param>
    /// <returns>The <see cref="SecretRecord"/>, or null when there is none.</returns>
    Task<SecretRecord?> Get(string eventStore, string @namespace, string name);

    /// <summary>
    /// Gets every global secret.
    /// </summary>
    /// <returns>The <see cref="SecretRecord"/>s.</returns>
    Task<IEnumerable<SecretRecord>> GetGlobal();

    /// <summary>
    /// Gets the secrets of an event store: its own and those of each of its namespaces.
    /// </summary>
    /// <param name="eventStore">The event store.</param>
    /// <returns>The <see cref="SecretRecord"/>s.</returns>
    Task<IEnumerable<SecretRecord>> GetForEventStore(string eventStore);
}
