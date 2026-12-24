// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections;

/// <summary>
/// Defines the outcome of trying to park one future.
/// </summary>
internal enum ParkOutcome
{
    /// <summary>
    /// Nothing was written, so the future is still pending.
    /// </summary>
    Unchanged = 0,

    /// <summary>
    /// The future is no longer pending.
    /// </summary>
    Settled = 1,

    /// <summary>
    /// Storage did not confirm the write, so the pending futures have to be read again.
    /// </summary>
    Uncertain = 2
}
