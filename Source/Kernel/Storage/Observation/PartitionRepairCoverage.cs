// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Storage.Observation;

#pragma warning disable CA1819 // The array is the persisted shape of a repair request

/// <summary>
/// Represents what the replay for a requested partition repair has to read.
/// </summary>
/// <param name="Through">The last <see cref="EventSequenceNumber"/> to replay.</param>
/// <param name="RetainOtherCounts">Whether the handled counts of other event types are kept.</param>
/// <param name="EventTypes">The <see cref="EventType">event types</see> to replay.</param>
[GenerateSerializer]
[Alias("Cratis.Chronicle.Storage.Observation.PartitionRepairCoverage")]
public record PartitionRepairCoverage([Id(0)] EventSequenceNumber Through, [Id(1)] bool RetainOtherCounts, [Id(2)] EventType[] EventTypes);
