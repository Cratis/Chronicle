// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.FailedPartitions.for_FailedPartitionConverters;

/// <summary>
/// Reads a known member from the JSON state without a mapping for the new retry start member.
/// </summary>
/// <param name="ObserverId">The identifier of the observer.</param>
public record LegacyFailedPartitionReader(ObserverId ObserverId);
