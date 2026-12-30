// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Sinks;

/// <summary>
/// Represents whether state written to an external service can be replayed.
/// </summary>
/// <remarks>
/// This is a policy that can only narrow what the write operations allow. Whether an operation is idempotent is declared on the operation;
/// <see cref="Allowed"/> over an operation that is not idempotent is refused when the read model is registered.
/// </remarks>
public enum ExternalServiceReplay
{
    /// <summary>
    /// A replay re-sends the state to the external service. Calls carry the same idempotency keys as the first time. Refused when a write operation the sink uses is not idempotent.
    /// </summary>
    Allowed = 0,

    /// <summary>
    /// The state cannot be replayed. The observer that writes it is not replayable.
    /// </summary>
    None = 1,

    /// <summary>
    /// Not stated: replay is allowed when every write operation the sink uses is idempotent, otherwise the observer is not replayable. This is the default.
    /// </summary>
    Derived = 2
}
