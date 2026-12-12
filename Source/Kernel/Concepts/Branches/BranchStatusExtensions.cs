// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches;

/// <summary>
/// Extension methods for <see cref="BranchStatus"/>.
/// </summary>
public static class BranchStatusExtensions
{
    /// <summary>
    /// Check whether a branch with the status still exists: it has not been merged, discarded or purged.
    /// </summary>
    /// <param name="status">The <see cref="BranchStatus"/> to check.</param>
    /// <returns>True if the branch is still open.</returns>
    public static bool IsOpen(this BranchStatus status) => status is BranchStatus.Active or BranchStatus.Expiring or BranchStatus.Expired;

    /// <summary>
    /// Check whether events can be appended to a branch with the status.
    /// </summary>
    /// <param name="status">The <see cref="BranchStatus"/> to check.</param>
    /// <returns>True if the branch is writable.</returns>
    public static bool IsWritable(this BranchStatus status) => status is BranchStatus.Active or BranchStatus.Expiring;
}
