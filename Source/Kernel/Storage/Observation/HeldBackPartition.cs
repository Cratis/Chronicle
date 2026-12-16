// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Storage.Observation;

/// <summary>
/// The range of live deliveries held back for a partition that still owed catch-up, persisted so a reactivation does not lose them.
/// </summary>
/// <param name="Partition">The held partition.</param>
/// <param name="First">The first held-back sequence number, or a lower bound of it.</param>
/// <param name="Last">The last held-back sequence number.</param>
[GenerateSerializer]
[Alias("Cratis.Chronicle.Storage.Observation.HeldBackPartition")]
public record HeldBackPartition([Id(0)] Key Partition, [Id(1)] EventSequenceNumber First, [Id(2)] EventSequenceNumber Last);
