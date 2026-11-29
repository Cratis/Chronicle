// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Observation;

/// <summary>
/// Represents the state of an observer joined with the count of its failed partitions.
/// </summary>
public class ObserverStateWithFailedPartitionCount : ObserverState
{
    /// <summary>
    /// Gets or sets the result of counting the failed partitions for the observer, via a <c language="csharp">$count</c> sub-pipeline.
    /// </summary>
    /// <remarks>
    /// Empty when the observer has no failed partitions; otherwise a single result holding the count.
    /// </remarks>
    public IEnumerable<AggregateCountResult> FailedPartitionCountResult { get; set; } = [];
}
