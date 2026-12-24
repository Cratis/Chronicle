// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections;

/// <summary>
/// Defines the outcome of checking whether one parked future can become pending again.
/// </summary>
internal enum ReadmissionCheck
{
    /// <summary>
    /// The future stays parked.
    /// </summary>
    Stays = 0,

    /// <summary>
    /// The future can become pending.
    /// </summary>
    Admitted = 1,

    /// <summary>
    /// The future was removed because its event was redacted.
    /// </summary>
    Removed = 2,

    /// <summary>
    /// The future was not checked, because the call already read as many events as it may.
    /// </summary>
    Postponed = 3
}
