// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ExternalServices;

namespace Cratis.Chronicle.Sinks;

/// <summary>
/// Defines a factory for the <see cref="IExternalServiceTransport"/> of an external service.
/// </summary>
public interface IExternalServiceTransports
{
    /// <summary>
    /// Find the registered external service a sink stores to.
    /// </summary>
    /// <param name="eventStore">The <see cref="EventStoreName"/>.</param>
    /// <param name="name">The <see cref="ExternalServiceName"/>.</param>
    /// <returns>The <see cref="ExternalServiceDefinition"/>.</returns>
    /// <exception cref="Captures.Engine.MissingExternalServiceForCapture">Thrown when the service is not registered.</exception>
    Task<ExternalServiceDefinition> Find(EventStoreName eventStore, ExternalServiceName name);

    /// <summary>
    /// Create the transport for an external service.
    /// </summary>
    /// <param name="eventStore">The <see cref="EventStoreName"/> the service is registered in.</param>
    /// <param name="definition">The <see cref="ExternalServiceDefinition"/>.</param>
    /// <returns>The <see cref="IExternalServiceTransport"/>.</returns>
    IExternalServiceTransport Create(EventStoreName eventStore, ExternalServiceDefinition definition);
}
