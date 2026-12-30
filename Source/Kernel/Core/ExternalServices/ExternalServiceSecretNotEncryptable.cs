// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ExternalServices;

/// <summary>
/// Exception that gets thrown when a credential of an external service cannot be encrypted with the encryption certificate.
/// </summary>
/// <param name="service">The name of the external service.</param>
/// <param name="what">What the credential is, such as the password or a header, without its value.</param>
/// <param name="inner">The cryptographic failure.</param>
public class ExternalServiceSecretNotEncryptable(string service, string what, Exception inner)
    : Exception(
        $"The {what} of external service '{service}' could not be encrypted with the encryption certificate; " +
        "an RSA certificate encrypts values only up to a size that depends on its key, so a very long token or header value does not fit.",
        inner);
