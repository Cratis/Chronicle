// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Observation;

/// <summary>
/// A page of failed partition summaries.
/// </summary>
/// <param name="Items">The summaries in identifier order.</param>
/// <param name="TotalCount">The total matching the observer filter before applying the cursor or page size.</param>
public record FailedPartitionSummaryPage(IReadOnlyList<FailedPartitionSummary> Items, long TotalCount);
