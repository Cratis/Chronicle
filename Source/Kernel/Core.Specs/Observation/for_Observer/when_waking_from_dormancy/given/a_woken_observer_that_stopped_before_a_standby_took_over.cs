// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy.given;

/// <summary>
/// An observer that woke without the client that held it, and whose activation ended before the standby had taken over.
/// </summary>
public class a_woken_observer_that_stopped_before_a_standby_took_over : a_dormant_client_observer_with_a_standby
{
    protected ObserverState _leftInStorage;

    void Establish() => _connectedClients.IsConnected(_activeClient.ConnectionId).Returns(false);

    /// <summary>
    /// Wakes the observer and ends its activation before the turn that hands it over.
    /// </summary>
    /// <param name="reason">Why the activation ends.</param>
    /// <returns>Awaitable task.</returns>
    protected async Task WakeAndStop(DeactivationReasonCode reason)
    {
        await Wake();
        await _observer.OnDeactivateAsync(new DeactivationReason(reason, "Stopped"), default);
        _leftInStorage = _stateStorage.State;
    }
}
