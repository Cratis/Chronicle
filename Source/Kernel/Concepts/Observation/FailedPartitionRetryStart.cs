// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Concepts.Observation;

/// <summary>
/// The inclusive position from which to retry a partition and the identity of that recovery start.
/// </summary>
/// <param name="Position">The first event not known to have been handled.</param>
/// <param name="Token">The identity rotated when the partition fails or its start changes.</param>
[GenerateSerializer]
[Alias("Cratis.Chronicle.Concepts.Observation.FailedPartitionRetryStart")]
public record FailedPartitionRetryStart([Id(0)] EventSequenceNumber Position, [Id(1)] Guid Token);
