// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle;

/// <summary>Local startup progress for a store on this client.</summary>
public enum EventStoreStartupState
{
    /// <summary>No active startup or registration has begun, or manual registration is still required.</summary>
    NotStarted = 0,

    /// <summary>The store is opening or awaiting a connection.</summary>
    Connecting = 1,

    /// <summary>Startup registration is in progress, including preparation and retry delays.</summary>
    Registering = 2,

    /// <summary>Startup registration for the current connection finished successfully.</summary>
    Completed = 3,

    /// <summary>Opening the store, preparing artifacts, or registering them failed.</summary>
    Failed = 4
}
