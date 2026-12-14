// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ScheduledAppends;

/// <summary>
/// The outcome of cancelling a scheduled append.
/// </summary>
public enum CancelScheduledAppendStatus
{
    /// <summary>
    /// The pending schedule was cancelled and its event will never be appended.
    /// </summary>
    Cancelled = 0,

    /// <summary>
    /// There is no schedule for the key.
    /// </summary>
    NotFound = 1,

    /// <summary>
    /// The schedule was already delivered, so its event is in the event sequence and cannot be cancelled.
    /// </summary>
    Delivered = 2,

    /// <summary>
    /// The schedule is being delivered right now. It is too late to cancel it.
    /// </summary>
    Delivering = 3,

    /// <summary>
    /// The schedule failed: delivery was refused until its attempts ran out. Scheduling the key again replaces it.
    /// </summary>
    Failed = 4,

    /// <summary>
    /// The schedule was already cancelled.
    /// </summary>
    AlreadyCancelled = 5
}
