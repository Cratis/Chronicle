// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;

namespace Cratis.Chronicle.ExternalServices;

/// <summary>
/// Defines a system for protecting the credentials of an <see cref="ExternalServiceDefinition"/> at rest.
/// </summary>
/// <remarks>
/// The credentials are the basic password, the bearer token, the OAuth client secret, the database password and the
/// values of sensitive headers (see <see cref="ExternalServiceSecrets.IsSensitiveHeader(string)"/>), both those of the service and those
/// of its operations. They are protected with the kernel's encryption certificate ring, exactly as the credentials of a webhook are,
/// so each protected value carries the key id of the certificate that wrote it.
/// </remarks>
public interface IExternalServiceSecrets
{
    /// <summary>
    /// Encrypts every credential that is not encrypted yet.
    /// </summary>
    /// <param name="definition">The definition holding the credentials as registered.</param>
    /// <param name="stored">The definition as stored, when there is one. A credential that has not changed keeps its stored text.</param>
    /// <returns>The definition with its credentials encrypted.</returns>
    /// <exception cref="Security.EncryptionCertificateNotConfigured">Thrown in a production build when a credential must be encrypted and no certificate is configured.</exception>
    /// <exception cref="ExternalServiceSecretNotEncryptable">Thrown when a credential is too long for the certificate to encrypt.</exception>
    ExternalServiceDefinition Protect(ExternalServiceDefinition definition, ExternalServiceDefinition? stored = null);

    /// <summary>
    /// Decrypts the credentials of the HTTP and database endpoints. A credential that is not encrypted is returned as it is.
    /// </summary>
    /// <param name="definition">The definition as stored.</param>
    /// <returns>The definition with the credentials of its endpoint in clear text, for use in a request. Never store or return it.</returns>
    ExternalServiceDefinition Reveal(ExternalServiceDefinition definition);

    /// <summary>
    /// Decrypts the header values of the write operations. A value that is not encrypted is returned as it is.
    /// </summary>
    /// <param name="definition">The definition as stored.</param>
    /// <returns>The definition with the header values of its operations in clear text, for use in a request. Never store or return it.</returns>
    ExternalServiceDefinition RevealOperations(ExternalServiceDefinition definition);

    /// <summary>
    /// Gets whether the definition holds a credential that is stored as clear text.
    /// </summary>
    /// <param name="definition">The definition as stored.</param>
    /// <returns>True when at least one credential is not encrypted.</returns>
    bool HasPlainTextSecrets(ExternalServiceDefinition definition);
}
