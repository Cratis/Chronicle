// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.ScheduledAppends;
using Cratis.Chronicle.Storage.ScheduledAppends;

namespace Cratis.Chronicle.EventSequences;

/// <summary>
/// Carries the schedules of one append to storage and brings back what storage did with them.
/// </summary>
/// <param name="schedules">The prepared schedules, in the order they were given.</param>
internal sealed class ScheduledAppendBatch(IReadOnlyList<ScheduledAppend> schedules)
{
    /// <summary>
    /// Gets the prepared schedules.
    /// </summary>
    public IReadOnlyList<ScheduledAppend> Schedules { get; } = schedules;

    /// <summary>
    /// Gets or sets the outcome of each schedule, once storage committed them.
    /// </summary>
    public IReadOnlyList<ScheduleResult>? Results { get; set; }

    /// <summary>
    /// Gets or sets the keys that were being delivered, when storage refused the append because of them.
    /// </summary>
    public IReadOnlyList<string> Delivering { get; set; } = [];

    /// <summary>
    /// Converts the stored outcomes to the results reported to the caller.
    /// </summary>
    /// <returns>The results, in the order of the schedules.</returns>
    public IReadOnlyList<ScheduleAppendResult> ToResults() =>
        (Results ?? []).Select(result => ScheduleAppendResult.Of(
            result.Outcome switch
            {
                ScheduleOutcome.Scheduled => ScheduleAppendStatus.Scheduled,
                ScheduleOutcome.AlreadyScheduled => ScheduleAppendStatus.AlreadyScheduled,
                _ => ScheduleAppendStatus.Delivering
            },
            result.Revision)).ToArray();
}
