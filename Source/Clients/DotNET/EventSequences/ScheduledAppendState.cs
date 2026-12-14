// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences;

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
    /// Being delivered: the kernel is appending the event.
    /// </summary>
    Delivering = 1,

    /// <summary>
    /// The event was appended.
    /// </summary>
    Delivered = 2,

    /// <summary>
    /// Cancelled before it was delivered. The event was never appended.
    /// </summary>
    Cancelled = 3,

    /// <summary>
    /// Delivery was refused until its attempts ran out. Scheduling the same key again replaces it.
    /// </summary>
    Failed = 4
}
