// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ScheduledAppends;

/// <summary>
/// Selects the scheduled appends a query returns by their state.
/// </summary>
public enum ScheduledAppendStateFilter
{
    /// <summary>
    /// Every state.
    /// </summary>
    Any = 0,

    /// <summary>
    /// Waiting for the due time.
    /// </summary>
    Pending = 1,

    /// <summary>
    /// Being delivered.
    /// </summary>
    Delivering = 2,

    /// <summary>
    /// Appended.
    /// </summary>
    Delivered = 3,

    /// <summary>
    /// Cancelled before it was delivered.
    /// </summary>
    Cancelled = 4,

    /// <summary>
    /// Refused until its attempts ran out.
    /// </summary>
    Failed = 5
}
