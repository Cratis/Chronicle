// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences;

/// <summary>
/// The result of scheduling an append.
/// </summary>
/// <param name="Status">The outcome.</param>
/// <param name="Revision">The revision now stored for the key. Zero when the append was rejected or its outcome is unknown.</param>
/// <param name="Errors">Why the append was rejected, when it was.</param>
public record ScheduleAppendResult(ScheduleAppendStatus Status, long Revision, IEnumerable<string> Errors)
{
    /// <summary>
    /// Gets whether the append is scheduled, now or already: the event will be appended when it is due.
    /// </summary>
    public bool IsScheduled => Status is ScheduleAppendStatus.Scheduled or ScheduleAppendStatus.AlreadyScheduled;
}
