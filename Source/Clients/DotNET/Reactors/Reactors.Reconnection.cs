// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Reactors;

public partial class Reactors
{
    bool _registeredBefore;
    bool _registersAgainAfterReconnect;

    /// <summary>
    /// Registers the reactors again whenever the connection is re-established.
    /// </summary>
    /// <remarks>
    /// A disconnect leaves every reactor pending until <see cref="Register()"/> runs on the new connection. The event
    /// store's automatic registration does that, but a store that registers its artifacts manually has no pass on
    /// reconnect, so without this its reactors would never receive events again. Only reactors that were registered
    /// before are started again.
    /// </remarks>
    internal void RegisterAgainAfterReconnect()
    {
        lock (_registerLock)
        {
            if (_released || _registersAgainAfterReconnect)
            {
                return;
            }

            _registersAgainAfterReconnect = true;
        }

        _eventStore.Connection.Lifecycle.OnConnected += ConnectionReestablished;
    }

    async Task ConnectionReestablished()
    {
        lock (_registerLock)
        {
            if (_released || !_registeredBefore)
            {
                return;
            }
        }

        if (!_eventStore.Connection.Lifecycle.IsConnected)
        {
            return;
        }

        await Register();
    }

    void StopRegisteringAgainAfterReconnect()
    {
        if (_registersAgainAfterReconnect)
        {
            _eventStore.Connection.Lifecycle.OnConnected -= ConnectionReestablished;
        }
    }
}
