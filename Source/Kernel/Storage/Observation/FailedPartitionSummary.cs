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
    int AttemptCount);
