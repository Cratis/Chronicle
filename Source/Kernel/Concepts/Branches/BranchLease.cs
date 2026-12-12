// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches;

/// <summary>
/// Represents the lease a branch is held by: how long it lives without activity, and how long it can still be
/// renewed or merged after it has expired.
/// </summary>
/// <param name="Duration">How long the branch lives after it was started or last renewed.</param>
/// <param name="GracePeriod">How long an expired branch stays, read-only, before it is purged.</param>
/// <remarks>
/// Both are required and supplied by the developer: there is no default and no upper limit, because only the
/// application knows how long its long-running process or simulation needs. The warning that the lease is about to
/// run out comes when the last <see cref="WarningFraction"/> of the duration starts.
/// </remarks>
[GenerateSerializer]
[Alias("Cratis.Chronicle.Concepts.Branches.BranchLease")]
public record BranchLease([Id(0)] TimeSpan Duration, [Id(1)] TimeSpan GracePeriod)
{
    /// <summary>
    /// The fraction of the duration, counted from the end, during which the branch is <see cref="BranchStatus.Expiring"/>.
    /// </summary>
    public const double WarningFraction = 0.2;

    /// <summary>
    /// Gets how long before expiry the branch becomes <see cref="BranchStatus.Expiring"/>.
    /// </summary>
    public TimeSpan WarningWindow => Duration * WarningFraction;

    /// <summary>
    /// Ensure a lease is usable.
    /// </summary>
    /// <param name="lease">The optional <see cref="BranchLease"/>.</param>
    /// <returns>The lease, for chaining.</returns>
    /// <exception cref="BranchLeaseRequired">There is no lease.</exception>
    /// <exception cref="InvalidBranchLease">The duration or the grace period is not positive.</exception>
    public static BranchLease EnsureValid(BranchLease? lease)
    {
        if (lease is null)
        {
            throw new BranchLeaseRequired();
        }

        if (lease.Duration <= TimeSpan.Zero)
        {
            throw new InvalidBranchLease($"the duration must be positive, it is {lease.Duration}");
        }

        return lease.GracePeriod <= TimeSpan.Zero
            ? throw new InvalidBranchLease($"the grace period must be positive, it is {lease.GracePeriod}")
            : lease;
    }
}
