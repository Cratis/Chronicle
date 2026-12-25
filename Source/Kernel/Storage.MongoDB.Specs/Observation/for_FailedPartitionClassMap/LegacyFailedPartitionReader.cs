// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Storage.MongoDB.Observation.for_FailedPartitionClassMap;

/// <summary>
/// Reads a known member from a failed partition without a mapping for the new retry start member.
/// </summary>
public class LegacyFailedPartitionReader
{
    /// <summary>Gets or sets the observer identifier.</summary>
    public ObserverId ObserverId { get; set; }
}
