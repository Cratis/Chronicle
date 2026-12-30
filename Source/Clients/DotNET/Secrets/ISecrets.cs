// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Secrets;

/// <summary>
/// Defines the write-only store of secrets the kernel uses when it calls other systems on behalf of an event store.
/// </summary>
/// <remarks>
/// <para>
/// A client writes a secret and an operation of an external service refers to it by name
/// (<see cref="ExternalServices.IHttpOperationBuilder.WithSecretHeader(string, string)"/> and
/// <see cref="ExternalServices.IHttpOperationBuilder.WithSecretValue(string, string)"/>). Nothing can read a value back: there is no
/// method for it here, and the kernel returns names and scopes only.
/// </para>
/// <para>
/// A secret is global, per event store or per namespace; when a name exists in more than one the narrowest one is used.
/// Register a secret before the external service that declares it, because a service that names a secret that is not stored is refused.
/// </para>
/// </remarks>
public interface ISecrets
{
    /// <summary>
    /// Stores a secret, replacing the one with the same name and scope.
    /// </summary>
    /// <param name="name">The name operations refer to the secret by: 1 to 200 letters, digits or <c language="csharp">- _ . @ :</c>.</param>
    /// <param name="value">The value. It is sent to the kernel and never returned.</param>
    /// <param name="scope">The <see cref="SecretStoreScope"/>; the event store by default.</param>
    /// <returns>Awaitable task.</returns>
    Task Set(string name, string value, SecretStoreScope scope = SecretStoreScope.EventStore);

    /// <summary>
    /// Removes a secret.
    /// </summary>
    /// <param name="name">The name of the secret.</param>
    /// <param name="scope">The <see cref="SecretStoreScope"/>; the event store by default.</param>
    /// <returns>True if the secret existed; false otherwise.</returns>
    Task<bool> Remove(string name, SecretStoreScope scope = SecretStoreScope.EventStore);

    /// <summary>
    /// Lists the secrets the event store can see: the global ones, its own and those of each of its namespaces. Names and scopes only.
    /// </summary>
    /// <returns>The <see cref="SecretDescription"/> of each secret.</returns>
    Task<IEnumerable<SecretDescription>> List();
}
