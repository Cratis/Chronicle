// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation;

/// <summary>The local start outcome for an observation registration.</summary>
internal enum ObserverStartState
{
    /// <summary>The registration is not running a start attempt.</summary>
    Pending,

    /// <summary>A start is waiting for services, pacing or subscription.</summary>
    Queued,

    /// <summary>The registration subscribed to its local observation stream.</summary>
    Opened,

    /// <summary>The stream could not open and is supervised by the reconnect loop.</summary>
    Supervised
}
