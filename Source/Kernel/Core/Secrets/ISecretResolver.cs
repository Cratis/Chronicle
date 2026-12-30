// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Secrets;

/// <summary>
/// Defines a system that finds the secret an event store and namespace sees under a name; the narrowest scope wins.
/// </summary>
public interface ISecretResolver
{
    /// <summary>
    /// Resolves the value of a secret.
    /// </summary>
    /// <param name="eventStore">The <see cref="EventStoreName"/> the request is built for.</param>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/> the request is built for, or null when no namespace applies.</param>
    /// <param name="name">The name of the secret.</param>
    /// <returns>The value.</returns>
    /// <exception cref="SecretNotFound">Thrown when no scope the caller sees holds the secret.</exception>
    Task<string> Resolve(EventStoreName eventStore, EventStoreNamespaceName? @namespace, string name);

    /// <summary>
    /// Gets whether an event store can see a secret in any scope: global, its own, or any of its namespaces.
    /// </summary>
    /// <param name="eventStore">The <see cref="EventStoreName"/>.</param>
    /// <param name="name">The name of the secret.</param>
    /// <returns>True when some scope holds a secret by that name.</returns>
    Task<bool> Exists(EventStoreName eventStore, string name);
}
