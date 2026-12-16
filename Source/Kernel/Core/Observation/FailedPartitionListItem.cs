// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation;

/// <summary>
/// List data about a failed partition, without its attempt history.
/// </summary>
/// <param name="Id">The failed partition identifier.</param>
/// <param name="ObserverId">The observer identifier.</param>
/// <param name="Partition">The partition key.</param>
/// <param name="IsResolved">Whether the failure has been resolved.</param>
/// <param name="IsQuarantined">Whether automatic retries are quarantined.</param>
/// <param name="AttemptCount">The number of retained attempts.</param>
public record FailedPartitionListItem(Guid Id, string ObserverId, string Partition, bool IsResolved, bool IsQuarantined, int AttemptCount)
{
    /// <summary>
    /// Gets when the last retained attempt occurred, or null if there are no attempts.
    /// </summary>
    public DateTimeOffset? LastAttemptAt { get; init; }

    /// <summary>
    /// Gets a payload-free description of the last failure category, at most 64 characters. Empty when there are no attempts.
    /// </summary>
    public string LastErrorGlimpse { get; init; } = string.Empty;
}
