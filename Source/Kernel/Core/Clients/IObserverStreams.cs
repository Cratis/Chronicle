// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Clients;

/// <summary>
/// Defines a grain that answers for the client observer streams held by one silo, keyed by the silo address.
/// </summary>
public interface IObserverStreams : IGrainWithStringKey
{
    /// <summary>
    /// Checks whether this silo has no stream for a connection observing an observer.
    /// </summary>
    /// <param name="connectionId">The connection that was observing.</param>
    /// <param name="observer">The <see cref="ObserverKey"/> of the observer.</param>
    /// <returns>True only when this silo is the one asked for and has no such stream; false when it observes or it cannot be known.</returns>
    /// <remarks>
    /// A silo only knows its own streams, and a replacement stream of a connection can be on another silo than the earlier one.
    /// </remarks>
    Task<bool> HasStoppedObserving(ConnectionId connectionId, ObserverKey observer);
}
