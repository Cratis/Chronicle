// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.EventSequences;

/// <summary>
/// Converts the wire messages of scheduled appends to the types of the client.
/// </summary>
static class ScheduledAppendConverters
{
    /// <summary>
    /// Converts the response to scheduling an append.
    /// </summary>
    /// <param name="response">The response.</param>
    /// <returns>The client result.</returns>
    internal static ScheduleAppendResult ToClient(this Contracts.Sequences.ScheduleAppendResponse response) =>
        new((ScheduleAppendStatus)(int)response.Status, response.Revision, response.Errors?.ToArray() ?? []);

    /// <summary>
    /// Converts what happened to a scheduled append that an append carried.
    /// </summary>
    /// <param name="result">The result.</param>
    /// <returns>The client result.</returns>
    internal static ScheduleAppendResult ToClient(this Contracts.ScheduledAppends.ScheduleAppendResult result) =>
        new((ScheduleAppendStatus)(int)result.Status, result.Revision, result.Errors?.ToArray() ?? []);

    /// <summary>
    /// Converts the response to cancelling a scheduled append.
    /// </summary>
    /// <param name="response">The response.</param>
    /// <returns>The client result.</returns>
    internal static CancelScheduledAppendResult ToClient(this Contracts.Sequences.CancelScheduledAppendResponse response) =>
        new((CancelScheduledAppendStatus)(int)response.Status);

    /// <summary>
    /// Converts a scheduled append.
    /// </summary>
    /// <param name="response">The response.</param>
    /// <returns>The client scheduled append.</returns>
    internal static ScheduledAppend ToClient(this Contracts.Sequences.ScheduledAppendSnapshotResponse response) =>
        new(
            response.Key,
            response.Revision,
            response.EventSourceId,
            response.EventType,
            response.Due,
            (ScheduledAppendState)(int)response.State,
            response.ScheduledAt,
            response.Attempts,
            response.NextAttempt,
            response.EndedAt,
            response.SequenceNumber is { } number ? new EventSequenceNumber(number) : null,
            response.LastError);
}
