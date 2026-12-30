// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Sinks;

/// <summary>
/// Represents whether state stored in an external service can be replayed.
/// </summary>
public enum ExternalServiceReplay
{
    /// <summary>
    /// A replay re-sends the state to the external service. Calls carry the same idempotency keys as the first time.
    /// </summary>
    Allowed = 0,

    /// <summary>
    /// The state cannot be replayed. The observer that writes it is not replayable.
    /// </summary>
    None = 1,

    /// <summary>
    /// Not stated: replay is allowed when every write operation the sink uses is idempotent, otherwise the state cannot be replayed.
    /// It is resolved against the registered services, so it is never stored as a decision.
    /// </summary>
    Derived = 2
}
