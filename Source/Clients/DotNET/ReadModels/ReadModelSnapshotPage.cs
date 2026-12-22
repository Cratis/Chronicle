// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels;

/// <summary>A page of read model snapshots in chronological order.</summary>
/// <typeparam name="TReadModel">The read model type.</typeparam>
/// <param name="Snapshots">The snapshots in the page.</param>
/// <param name="ContinuationToken">The token for the next page, if any.</param>
public record ReadModelSnapshotPage<TReadModel>(IEnumerable<ReadModelSnapshot<TReadModel>> Snapshots, ReadModelSnapshotContinuationToken? ContinuationToken)
{
    /// <summary>Gets a value indicating whether there are more snapshots to retrieve.</summary>
    public bool HasMore => ContinuationToken is not null;
}
