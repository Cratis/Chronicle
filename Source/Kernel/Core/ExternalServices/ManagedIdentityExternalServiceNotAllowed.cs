// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;

namespace Cratis.Chronicle.ExternalServices;

/// <summary>
/// The exception that is thrown when an external service requests an identity, scope or host the operator has not approved.
/// </summary>
/// <param name="name">The <see cref="ExternalServiceName"/> of the external service.</param>
public class ManagedIdentityExternalServiceNotAllowed(ExternalServiceName name)
    : Exception($"The managed identity of the external service '{name}' is not approved by the ExternalServices:ManagedIdentity kernel configuration.");
