// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Clients;

public partial class ConnectedClients
{
    /// <inheritdoc/>
    public Task RecordObserver(ConnectionId connectionId, ObserverKey observer)
    {
        if (_clients.TryGetValue(connectionId, out var entry))
        {
            entry.Observers.Add(observer);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task<bool> HasStoppedObserving(ConnectionId connectionId, ObserverKey observer)
    {
        // The activation can be placed on another silo than its key names, and that silo's mediators prove nothing.
        if (localSiloDetails is null || reactorMediator is null || reducerMediator is null ||
            !SiloAddress.FromParsableString(this.GetPrimaryKeyString()).Equals(localSiloDetails.SiloAddress))
        {
            return Task.FromResult(false);
        }

        return Task.FromResult(
            !reactorMediator.IsObserving(observer.ObserverId, connectionId, observer.EventStore, observer.Namespace) &&
            !reducerMediator.IsObserving(observer.ObserverId, connectionId, observer.EventStore, observer.Namespace));
    }
}
