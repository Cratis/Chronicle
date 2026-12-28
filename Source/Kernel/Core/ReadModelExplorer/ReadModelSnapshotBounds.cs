// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModelExplorer;

/// <summary>The optional bounds of a snapshot request.</summary>
/// <param name="From">The first eligible snapshot's minimum first event sequence number.</param>
/// <param name="To">The highest event sequence number to fold.</param>
/// <param name="Limit">The requested number of snapshots per page.</param>
/// <param name="ContinuationToken">The opaque continuation token from the previous page.</param>
internal record ReadModelSnapshotBounds(ulong? From, ulong? To, int? Limit, string? ContinuationToken)
{
    /// <summary>Gets a value indicating whether the caller opted in to bounds.</summary>
    public bool IsBounded => From.HasValue || To.HasValue || Limit.HasValue || !string.IsNullOrEmpty(ContinuationToken);
}
