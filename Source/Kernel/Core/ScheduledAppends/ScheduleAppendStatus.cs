// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ScheduledAppends;

/// <summary>
/// The outcome of scheduling an append.
/// </summary>
public enum ScheduleAppendStatus
{
    /// <summary>
    /// The append was scheduled, as a new schedule or as a new revision that replaced a pending one.
    /// </summary>
    Scheduled = 0,

    /// <summary>
    /// The same append is already pending for the key; nothing changed.
    /// </summary>
    AlreadyScheduled = 1,

    /// <summary>
    /// The key is being delivered right now and cannot be replaced; try again once it has been delivered.
    /// </summary>
    Delivering = 2,

    /// <summary>
    /// The event cannot be scheduled: its type is not registered, its content does not satisfy its schema, or it carries personal data.
    /// </summary>
    Rejected = 3,

    /// <summary>
    /// The events were appended together with the schedule, but the acknowledgment was lost and what happened to this schedule could not be established. Read the schedule to see what is stored for the key now.
    /// </summary>
    OutcomeUnknown = 4
}
