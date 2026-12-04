// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation;

/// <summary>The local start outcome for an observation registration.</summary>
internal enum ObserverStartState
{
    /// <summary>The registration is not running a start attempt.</summary>
    Pending = 0,

    /// <summary>A start is waiting for services, pacing or subscription.</summary>
    Queued = 1,

    /// <summary>The registration subscribed to its local observation stream.</summary>
    Opened = 2,

    /// <summary>The stream could not open and is supervised by the reconnect loop.</summary>
    Supervised = 3
}
