// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Reactors.Clients;
using Cratis.Chronicle.Observation.Reducers.Clients;

namespace Cratis.Chronicle.Clients;

/// <summary>
/// Represents an implementation of <see cref="IObserverStreams"/>.
/// </summary>
/// <remarks>
/// A grain of its own rather than a method on <see cref="IConnectedClients"/>: raising the version of that interface would
/// displace the live registry of an earlier silo during a rolling upgrade.
/// </remarks>
/// <param name="localSiloDetails">The <see cref="ILocalSiloDetails"/> naming the silo this activation runs on.</param>
/// <param name="reactorMediator">The <see cref="IReactorMediator"/> holding the reactor streams of this silo.</param>
/// <param name="reducerMediator">The <see cref="IReducerMediator"/> holding the reducer streams of this silo.</param>
[ConnectedClientsPlacement]
public class ObserverStreams(
    ILocalSiloDetails localSiloDetails,
    IReactorMediator reactorMediator,
    IReducerMediator reducerMediator) : Grain, IObserverStreams
{
    /// <inheritdoc/>
    public Task<bool> HasStoppedObserving(ConnectionId connectionId, ObserverKey observer)
    {
        // The activation can be placed on another silo than its key names, and that silo's mediators prove nothing.
        if (!SiloAddress.FromParsableString(this.GetPrimaryKeyString()).Equals(localSiloDetails.SiloAddress))
        {
            return Task.FromResult(false);
        }

        return Task.FromResult(
            !reactorMediator.IsObserving(observer.ObserverId, connectionId, observer.EventStore, observer.Namespace) &&
            !reducerMediator.IsObserving(observer.ObserverId, connectionId, observer.EventStore, observer.Namespace));
    }
}
