// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Defines a system that knows which client observer delivery streams are registered on this silo.
/// </summary>
public interface IClientObserverStreams
{
    /// <summary>
    /// Gets whether this silo holds a live delivery stream for an observer and connection.
    /// </summary>
    /// <param name="observer">The <see cref="ObserverKey"/> of the observer.</param>
    /// <param name="observerType">The <see cref="ObserverType"/> of the observer.</param>
    /// <param name="connectionId">The <see cref="ConnectionId"/> of the connection.</param>
    /// <returns>True when a live stream is registered; otherwise false.</returns>
    /// <remarks>
    /// A stream is registered only after the registration verified the connection owner and the access to the event store,
    /// and is removed when the stream ends or its access is revoked, so a registered stream is an authorized one.
    /// </remarks>
    bool IsLive(ObserverKey observer, ObserverType observerType, ConnectionId connectionId);
}
