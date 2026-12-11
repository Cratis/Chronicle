// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// The exception that is thrown when a merge is rejected because the origin changed event sources the rehearsal or branch also changed.
/// </summary>
/// <param name="scope">The <see cref="BranchScope"/> that was merged.</param>
/// <param name="conflicts">The <see cref="BranchMergeConflict">conflicts</see>.</param>
public class BranchMergeConflicts(BranchScope scope, IEnumerable<BranchMergeConflict> conflicts)
    : Exception($"Merging '{scope}' was rejected: its origin changed {string.Join(", ", conflicts.Select(_ => $"'{_.EventSourceId}' in '{_.EventSequenceId}'"))} after it last saw them. Nothing was merged.")
{
    /// <summary>
    /// Gets the conflicts.
    /// </summary>
    public IEnumerable<BranchMergeConflict> Conflicts { get; } = [.. conflicts];
}
