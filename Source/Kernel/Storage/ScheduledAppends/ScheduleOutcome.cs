// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.ScheduledAppends;

/// <summary>
/// The outcome of storing a schedule.
/// </summary>
public enum ScheduleOutcome
{
    /// <summary>
    /// A new revision was stored.
    /// </summary>
    Scheduled = 0,

    /// <summary>
    /// The same content is already pending for the key; nothing changed.
    /// </summary>
    AlreadyScheduled = 1,

    /// <summary>
    /// The key is being delivered and cannot be replaced.
    /// </summary>
    Delivering = 2
}
