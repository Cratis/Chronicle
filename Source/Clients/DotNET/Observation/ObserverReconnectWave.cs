// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Counts streams reopened during an overlapping wave of reconnect work in one observer registry.
/// </summary>
internal sealed class ObserverReconnectWave
{
    readonly Lock _lock = new();
    int _active;
    int _reopened;

    /// <summary>
    /// Records that a handler has started reconnect supervision.
    /// </summary>
    public void Enter()
    {
        lock (_lock)
        {
            _active++;
        }
    }

    /// <summary>
    /// Records that a handler has left reconnect supervision.
    /// </summary>
    /// <param name="reopened">Whether the handler reopened its stream.</param>
    /// <returns>The number of streams reopened if the wave ended with any reopenings; otherwise <see langword="null"/>.</returns>
    public int? Leave(bool reopened)
    {
        lock (_lock)
        {
            if (reopened)
            {
                _reopened++;
            }

            if (--_active != 0 || _reopened == 0)
            {
                return null;
            }

            var count = _reopened;
            _reopened = 0;
            return count;
        }
    }
}
