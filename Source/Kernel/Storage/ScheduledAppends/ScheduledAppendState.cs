// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.ScheduledAppends;

/// <summary>
/// The state of a scheduled append.
/// </summary>
public enum ScheduledAppendState
{
    /// <summary>
    /// Waiting for its due time. Only a pending schedule can be replaced or cancelled.
    /// </summary>
    Pending = 0,

    /// <summary>
    /// Claimed for delivery. A claim whose lease has expired is taken again, which the idempotent append makes safe.
    /// </summary>
    Delivering = 1,

    /// <summary>
    /// The event was appended.
    /// </summary>
    Delivered = 2,

    /// <summary>
    /// Cancelled before it was delivered.
    /// </summary>
    Cancelled = 3,

    /// <summary>
    /// Delivery was refused until its attempts ran out. Scheduling the same key again replaces it.
    /// </summary>
    Failed = 4
}
