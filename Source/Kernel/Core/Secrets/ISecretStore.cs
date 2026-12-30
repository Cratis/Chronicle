// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Secrets;

/// <summary>
/// Defines the kernel's write-only store of the secrets a client has registered for it to use.
/// </summary>
/// <remarks>
/// <para>
/// This is separate from <see cref="Storage.Compliance.IEncryptionKeyStorage"/>, which holds data encryption keys with fencing and
/// erasure semantics for compliance. A secret store only keeps values the kernel presents to other systems when it builds a request.
/// </para>
/// <para>
/// The only reader of a value is the kernel itself, through <see cref="Get"/>; no query, event, log or error message carries one.
/// The default backend is the configured database, with every value encrypted with the encryption certificate ring. When HashiCorp Vault
/// or Azure Key Vault is configured for encryption keys, that vault holds the secrets instead. Isolation between event stores comes
/// from the address the backend keeps a secret under, not from the certificate.
/// </para>
/// </remarks>
public interface ISecretStore
{
    /// <summary>
    /// Stores a secret, replacing the one with the same address.
    /// </summary>
    /// <param name="address">The <see cref="SecretAddress"/>.</param>
    /// <param name="value">The value. It is not logged and not returned by any operation.</param>
    /// <returns>Awaitable task.</returns>
    Task Set(SecretAddress address, string value);

    /// <summary>
    /// Removes a secret.
    /// </summary>
    /// <param name="address">The <see cref="SecretAddress"/>.</param>
    /// <returns>True if the secret existed; false otherwise.</returns>
    Task<bool> Remove(SecretAddress address);

    /// <summary>
    /// Gets the value of the secret with exactly this address. Only the kernel calls this, when it builds a request.
    /// </summary>
    /// <param name="address">The <see cref="SecretAddress"/>.</param>
    /// <returns>The value, or null when no secret has this address.</returns>
    Task<string?> Get(SecretAddress address);

    /// <summary>
    /// Lists the secrets an event store can see: the global ones, its own and those of each of its namespaces.
    /// </summary>
    /// <param name="eventStore">The event store.</param>
    /// <returns>The <see cref="SecretEntry"/> of each secret; names and scopes only.</returns>
    Task<IReadOnlyList<SecretEntry>> List(string eventStore);
}
