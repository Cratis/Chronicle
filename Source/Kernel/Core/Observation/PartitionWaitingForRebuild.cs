// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Represents a partition held for a replay whose job is missing and may still be writing.
/// </summary>
/// <param name="Partition">The partition that is held.</param>
/// <param name="Until">The stored end of the wait.</param>
public record PartitionWaitingForRebuild(string Partition, DateTimeOffset Until);
