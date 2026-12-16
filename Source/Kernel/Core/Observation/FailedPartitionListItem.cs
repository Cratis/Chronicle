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
public record FailedPartitionListItem(Guid Id, string ObserverId, string Partition, bool IsResolved, bool IsQuarantined, int AttemptCount);
