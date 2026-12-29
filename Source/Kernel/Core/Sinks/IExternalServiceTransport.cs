// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Cratis.Chronicle.Sinks;

/// <summary>
/// Defines how a sink talks to an external service: it carries the operations the sink names to the service.
/// </summary>
public interface IExternalServiceTransport
{
    /// <summary>
    /// Read the state of an instance.
    /// </summary>
    /// <param name="operation">The name of the read operation.</param>
    /// <param name="key">The key of the instance.</param>
    /// <param name="call">The <see cref="ExternalServiceCall"/>.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <returns>The state of the instance, or null when the service has none.</returns>
    Task<JsonObject?> Read(string operation, ExternalServiceKey key, ExternalServiceCall call, CancellationToken cancellationToken);

    /// <summary>
    /// Create or replace the state of an instance.
    /// </summary>
    /// <param name="operation">The name of the upsert operation.</param>
    /// <param name="key">The key of the instance.</param>
    /// <param name="state">The state, in the shape the external service expects.</param>
    /// <param name="call">The <see cref="ExternalServiceCall"/>.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <param name="current">The state read back from the service, which an operation that sends a patch computes it against; null when the service has none.</param>
    /// <returns>The task.</returns>
    Task Upsert(string operation, ExternalServiceKey key, JsonObject state, ExternalServiceCall call, CancellationToken cancellationToken, JsonObject? current = null);

    /// <summary>
    /// Remove an instance.
    /// </summary>
    /// <param name="operation">The name of the remove operation.</param>
    /// <param name="key">The key of the instance.</param>
    /// <param name="call">The <see cref="ExternalServiceCall"/>.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <returns>The task.</returns>
    Task Remove(string operation, ExternalServiceKey key, ExternalServiceCall call, CancellationToken cancellationToken);
}
