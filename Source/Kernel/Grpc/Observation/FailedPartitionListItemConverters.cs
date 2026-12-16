// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation;

namespace Cratis.Chronicle.Services.Observation;

/// <summary>
/// Converts a failed partition list item to its generated nested transport message.
/// </summary>
internal static class FailedPartitionListItemConverters
{
    /// <summary>
    /// Converts a list item without attempt history.
    /// </summary>
    /// <param name="source">The source item.</param>
    /// <returns>The transport item.</returns>
    public static Contracts.Observation.FailedPartitionListItem ToContract(this FailedPartitionListItem source)
    {
        var contract = new Contracts.Observation.FailedPartitionListItem
        {
            Id = source.Id,
            ObserverId = source.ObserverId,
            Partition = source.Partition,
            IsResolved = source.IsResolved,
            IsQuarantined = source.IsQuarantined,
            AttemptCount = source.AttemptCount,
            LastErrorGlimpse = source.LastErrorGlimpse
        };
        if (source.LastAttemptAt is { } lastAttemptAt)
        {
            contract.LastAttemptAt = lastAttemptAt;
        }
        return contract;
    }
}
