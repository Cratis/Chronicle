// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Reactors.Clients;
using Cratis.Chronicle.Observation.Reducers.Clients;
using Cratis.DependencyInjection;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Represents an implementation of <see cref="IClientObserverStreams"/>.
/// </summary>
/// <param name="reactorMediator">The <see cref="IReactorMediator"/> holding the reactor streams of this silo.</param>
/// <param name="reducerMediator">The <see cref="IReducerMediator"/> holding the reducer streams of this silo.</param>
[Singleton]
public class ClientObserverStreams(IReactorMediator reactorMediator, IReducerMediator reducerMediator) : IClientObserverStreams
{
    /// <inheritdoc/>
    public bool IsLive(ObserverKey observer, ObserverType observerType, ConnectionId connectionId) => observerType switch
    {
        ObserverType.Reactor => reactorMediator.HasSubscription(observer.ObserverId, connectionId, observer.EventStore, observer.Namespace),
        ObserverType.Reducer => reducerMediator.HasSubscription(observer.ObserverId, connectionId, observer.EventStore, observer.Namespace),
        _ => false
    };
}
