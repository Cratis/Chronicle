// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ScheduledAppends;

/// <summary>
/// The result of scheduling an append.
/// </summary>
/// <param name="Status">The outcome.</param>
/// <param name="Revision">The revision now stored for the key. Zero when the append was rejected or its outcome is unknown.</param>
/// <param name="Errors">Why the append was rejected.</param>
[GenerateSerializer]
public record ScheduleAppendResult(
    [property: Id(0)] ScheduleAppendStatus Status,
    [property: Id(1)] long Revision,
    [property: Id(2)] IEnumerable<string> Errors)
{
    /// <summary>
    /// Creates a result without errors.
    /// </summary>
    /// <param name="status">The outcome.</param>
    /// <param name="revision">The revision.</param>
    /// <returns>The result.</returns>
    public static ScheduleAppendResult Of(ScheduleAppendStatus status, long revision) => new(status, revision, []);

    /// <summary>
    /// Creates the result of a rejected append.
    /// </summary>
    /// <param name="errors">Why it was rejected.</param>
    /// <returns>The result.</returns>
    public static ScheduleAppendResult Rejected(IEnumerable<string> errors) => new(ScheduleAppendStatus.Rejected, 0, errors);
}
