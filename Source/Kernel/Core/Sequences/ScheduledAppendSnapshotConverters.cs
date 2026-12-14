// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.ScheduledAppends;
using Cratis.Chronicle.Storage.ScheduledAppends;

namespace Cratis.Chronicle.Sequences;

/// <summary>
/// Converts stored scheduled appends to what a query returns.
/// </summary>
static class ScheduledAppendSnapshotConverters
{
    /// <summary>
    /// Converts a stored schedule to its snapshot.
    /// </summary>
    /// <param name="schedule">The stored schedule.</param>
    /// <returns>The snapshot.</returns>
    internal static ScheduledAppendSnapshot From(ScheduledAppend schedule) => new(
        schedule.EventSequenceId,
        schedule.Key,
        schedule.Revision,
        schedule.EventSourceId,
        schedule.EventType,
        schedule.Due,
        schedule.State,
        schedule.ScheduledAt,
        schedule.Attempts,
        schedule.NextAttempt,
        schedule.EndedAt,
        schedule.SequenceNumber,
        schedule.LastError);

    /// <summary>
    /// Converts a state filter to the state it selects.
    /// </summary>
    /// <param name="filter">The filter.</param>
    /// <returns>The state, or null for any.</returns>
    internal static ScheduledAppendState? ToStorage(this ScheduledAppendStateFilter filter) => filter switch
    {
        ScheduledAppendStateFilter.Pending => ScheduledAppendState.Pending,
        ScheduledAppendStateFilter.Delivering => ScheduledAppendState.Delivering,
        ScheduledAppendStateFilter.Delivered => ScheduledAppendState.Delivered,
        ScheduledAppendStateFilter.Cancelled => ScheduledAppendState.Cancelled,
        ScheduledAppendStateFilter.Failed => ScheduledAppendState.Failed,
        _ => null
    };
}
