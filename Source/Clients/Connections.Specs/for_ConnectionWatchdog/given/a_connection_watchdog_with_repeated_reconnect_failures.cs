// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections.for_ConnectionWatchdog.given;

public class a_connection_watchdog_with_repeated_reconnect_failures : a_connection_watchdog
{
    void Establish()
    {
        // The poll and initial wait precede the seven retry waits.
        HoldMonitorAtDelay(9);
        _reconnect = () => _reconnectCalls <= 7 ? throw new SimulatedFailure() : _cancellationTokenSource.CancelAsync();
        _time.Advance(TimeSpan.FromSeconds(6));
    }
}
