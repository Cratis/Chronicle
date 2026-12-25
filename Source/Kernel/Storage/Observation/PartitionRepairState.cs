// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Storage.Observation;

/// <summary>
/// Represents a requested replay of a partition that has not run yet, persisted so a reactivation does not lose it.
/// </summary>
/// <param name="Partition">The partition to replay.</param>
/// <param name="Reason">Why the replay was requested.</param>
/// <param name="Scope">How much has to be replayed.</param>
/// <param name="Coverage">What the replay has to read, or null for everything the observer reads when the replay starts.</param>
/// <param name="RequestedAt">The observer's <see cref="OwnershipRevision"/> when the request was stored. Only a replay granted a later epoch answers it.</param>
[GenerateSerializer]
[Alias("Cratis.Chronicle.Storage.Observation.PartitionRepairState")]
public record PartitionRepairState(
    [Id(0)] Key Partition,
    [Id(1)] PartitionRepairReason Reason,
    [Id(2)] PartitionRepairScope Scope,
    [Id(3)] PartitionRepairCoverage? Coverage,
    [Id(4)] OwnershipRevision RequestedAt);
