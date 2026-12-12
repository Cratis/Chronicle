// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Represents the lease a branch is held by.
/// </summary>
/// <param name="Duration">How long the branch lives after it was started or last renewed.</param>
/// <param name="GracePeriod">How long an expired branch stays, read-only, before it is purged.</param>
/// <remarks>
/// Both are required: there is no default and no upper limit, because only the application knows how long its work
/// needs. A branch is warned about during the last fifth of its lease, is read-only once the lease ran out, and can
/// still be renewed until the grace period ends; then it is purged.
/// </remarks>
public record BranchLease(TimeSpan Duration, TimeSpan GracePeriod)
{
    /// <summary>
    /// Ensure the lease is usable.
    /// </summary>
    /// <returns>The lease, for chaining.</returns>
    /// <exception cref="InvalidBranchLease">The duration or the grace period is not positive.</exception>
    public BranchLease EnsureValid() =>
        Duration <= TimeSpan.Zero || GracePeriod <= TimeSpan.Zero ? throw new InvalidBranchLease(this) : this;
}
