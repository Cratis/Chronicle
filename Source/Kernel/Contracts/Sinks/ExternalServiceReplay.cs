// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Contracts.Sinks;

/// <summary>
/// Represents whether state stored in an external service can be replayed.
/// </summary>
public enum ExternalServiceReplay
{
    /// <summary>
    /// A replay re-sends the state with the same idempotency keys.
    /// </summary>
    Allowed = 0,

    /// <summary>
    /// The state cannot be replayed; the observer is not replayable.
    /// </summary>
    Disallowed = 1,

    /// <summary>
    /// Not stated; replay is allowed when every write operation the sink uses is idempotent.
    /// </summary>
    Derived = 2
}
