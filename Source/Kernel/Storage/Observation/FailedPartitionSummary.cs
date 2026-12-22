// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Storage.Observation;

/// <summary>
/// A failed partition without its attempt history or recovery state.
/// </summary>
/// <param name="Id">The identifier of the failed partition.</param>
/// <param name="ObserverId">The identifier of the observer it belongs to.</param>
/// <param name="Partition">The partition key.</param>
/// <param name="IsResolved">Whether the failure has been resolved.</param>
/// <param name="IsQuarantined">Whether automatic retries are quarantined.</param>
/// <param name="AttemptCount">The number of retained attempts.</param>
public record FailedPartitionSummary(
    FailedPartitionId Id,
    ObserverId ObserverId,
    Key Partition,
    bool IsResolved,
    bool IsQuarantined,
    int AttemptCount)
{
    /// <summary>
    /// Gets when the last retained attempt occurred, or null if there are no attempts.
    /// </summary>
    public DateTimeOffset? LastAttemptAt { get; init; }

    /// <summary>
    /// Gets the failure category of the last retained attempt, if it was classified.
    /// </summary>
    public FailureKind LastFailureKind { get; init; }

    /// <summary>
    /// Gets a payload-free error description of at most 64 characters, or an empty string if there are no attempts.
    /// </summary>
    /// <remarks>
    /// Use only the stored failure category. Exception messages may contain event payloads, so even a truncated
    /// raw message is not safe to expose in a summary.
    /// </remarks>
    public string LastErrorGlimpse => LastAttemptAt is null ? string.Empty : Describe(LastFailureKind);

    static string Describe(FailureKind kind)
    {
        const int MaximumLength = 64;
        var description = kind switch
        {
            FailureKind.Handling => "Event handler failed",
            FailureKind.Timeout => "Event handler timed out",
            FailureKind.Disconnected => "Event handler disconnected",
            FailureKind.WaitingForHandler => "Waiting for an event handler",
            FailureKind.ProtectedContentUnavailable => "Waiting for the encryption key store",
            _ => "Attempt failed"
        };
        return description[..Math.Min(MaximumLength, description.Length)];
    }
}
