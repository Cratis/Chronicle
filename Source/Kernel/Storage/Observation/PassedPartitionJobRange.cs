// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Storage.Observation;

/// <summary>
/// A range the observer's cursor passed when a partition job completed.
/// </summary>
/// <param name="Partition">The completing partition, or null for a merged range that may apply to any partition.</param>
/// <param name="From">The cursor before completion (inclusive).</param>
/// <param name="To">The cursor after completion (exclusive).</param>
[GenerateSerializer]
[Alias("Cratis.Chronicle.Storage.Observation.PassedPartitionJobRange")]
public record PassedPartitionJobRange([Id(0)] Key? Partition, [Id(1)] EventSequenceNumber From, [Id(2)] EventSequenceNumber To);
