// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Represents whether the clients a durable subscription names are connected.
/// </summary>
public enum NamedClientsState
{
    /// <summary>
    /// At least one named target or standby is connected.
    /// </summary>
    Connected = 0,

    /// <summary>
    /// Every named client was looked up and none is connected.
    /// </summary>
    Absent = 1,

    /// <summary>
    /// No named client is connected, and at least one could not be looked up.
    /// </summary>
    Unknown = 2
}
