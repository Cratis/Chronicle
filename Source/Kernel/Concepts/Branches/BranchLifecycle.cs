// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches;

/// <summary>
/// The rules for how a branch moves through its lease: Active → Expiring → Expired → Purged, renewal, and discarding.
/// </summary>
/// <remarks>
/// The rules are pure: they take the time as an argument and return the new catalog entry together with every status
/// the branch passed through, so whoever applies them can record each transition rather than only the last one.
/// A branch that was not looked at for a long time still reports that it expired before it was purged.
/// Rehearsals are exempt from the lease and always stay <see cref="BranchStatus.Active"/>.
/// </remarks>
public static class BranchLifecycle
{
    /// <summary>
    /// The part of a lease that must have passed since it was last renewed before activity renews it again.
    /// </summary>
    /// <remarks>
    /// Activity renews a lease so that a branch in use does not expire, but recording a renewal for every append would
    /// flood the system sequence. Renewing once a tenth of the lease has passed keeps at least 90% of it ahead.
    /// </remarks>
    public const double ActivityRenewalFraction = 0.1;

    /// <summary>
    /// Prepare a branch for being written to: it must be writable, and activity renews its lease.
    /// </summary>
    /// <param name="branch">The <see cref="BranchDescriptor"/>.</param>
    /// <param name="now">The time of the activity.</param>
    /// <returns>The <see cref="BranchTransition"/>; without changes for a rehearsal or a lease renewed recently.</returns>
    /// <exception cref="BranchIsReadOnly">The branch has expired or ended.</exception>
    public static BranchTransition RenewOnActivity(BranchDescriptor branch, DateTimeOffset now)
    {
        if (branch.IsRehearsal)
        {
            return new(branch, []);
        }

        EnsureWritable(branch, now);
        var lastRenewed = branch.LeaseExpires!.Value - branch.Lease!.Duration;
        return now - lastRenewed >= branch.Lease.Duration * ActivityRenewalFraction
            ? Renew(branch, now)
            : Advance(branch, now);
    }

    /// <summary>
    /// Get the status a branch has at a given time.
    /// </summary>
    /// <param name="branch">The <see cref="BranchDescriptor"/>.</param>
    /// <param name="now">The time to get the status at.</param>
    /// <returns>The <see cref="BranchStatus"/>.</returns>
    public static BranchStatus StatusAt(BranchDescriptor branch, DateTimeOffset now)
    {
        if (!branch.Status.IsOpen() || branch.IsRehearsal || branch.LeaseExpires is null)
        {
            return branch.Status;
        }

        if (now >= branch.GraceEnds)
        {
            return BranchStatus.Purged;
        }

        if (now >= branch.LeaseExpires)
        {
            return BranchStatus.Expired;
        }

        return now >= branch.ExpiringFrom ? BranchStatus.Expiring : BranchStatus.Active;
    }

    /// <summary>
    /// Advance a branch to the status it has at a given time.
    /// </summary>
    /// <param name="branch">The <see cref="BranchDescriptor"/>.</param>
    /// <param name="now">The current time.</param>
    /// <returns>The <see cref="BranchTransition"/>, with every status entered on the way in order.</returns>
    public static BranchTransition Advance(BranchDescriptor branch, DateTimeOffset now)
    {
        var target = StatusAt(branch, now);
        if (target == branch.Status)
        {
            return new(branch, []);
        }

        var entered = new List<BranchStatus>();
        for (var status = branch.Status + 1; status <= target; status++)
        {
            if (status is BranchStatus.Expiring or BranchStatus.Expired or BranchStatus.Purged)
            {
                entered.Add(status);
            }
        }

        return new(branch with { Status = target, LastChanged = now }, entered);
    }

    /// <summary>
    /// Renew the lease of a branch, making it active again for a full lease duration.
    /// </summary>
    /// <param name="branch">The <see cref="BranchDescriptor"/>.</param>
    /// <param name="now">The current time.</param>
    /// <returns>The <see cref="BranchTransition"/>: any status the branch reached before the renewal, then <see cref="BranchStatus.Active"/>.</returns>
    /// <exception cref="RehearsalsHaveNoLease">The branch is a rehearsal.</exception>
    /// <exception cref="BranchIsNotOpen">The branch has been merged, discarded or purged.</exception>
    public static BranchTransition Renew(BranchDescriptor branch, DateTimeOffset now)
    {
        if (branch.IsRehearsal)
        {
            throw new RehearsalsHaveNoLease(branch.Name);
        }

        var advanced = Advance(branch, now);
        EnsureOpen(advanced.Branch);

        var renewed = advanced.Branch with
        {
            Status = BranchStatus.Active,
            LeaseExpires = now + advanced.Branch.Lease!.Duration,
            LastChanged = now
        };
        return new(renewed, [.. advanced.Entered, BranchStatus.Active]);
    }

    /// <summary>
    /// Discard a branch on purpose.
    /// </summary>
    /// <param name="branch">The <see cref="BranchDescriptor"/>.</param>
    /// <param name="now">The current time.</param>
    /// <returns>The <see cref="BranchTransition"/>: any status the branch reached before it was discarded, then <see cref="BranchStatus.Discarded"/>.</returns>
    /// <exception cref="RehearsalsCannotBeDiscarded">The branch is a rehearsal.</exception>
    /// <exception cref="BranchIsNotOpen">The branch has already been merged, discarded or purged.</exception>
    public static BranchTransition Discard(BranchDescriptor branch, DateTimeOffset now)
    {
        if (branch.IsRehearsal)
        {
            throw new RehearsalsCannotBeDiscarded(branch.Name);
        }

        var advanced = Advance(branch, now);
        EnsureOpen(advanced.Branch);
        return new(advanced.Branch with { Status = BranchStatus.Discarded, LastChanged = now }, [.. advanced.Entered, BranchStatus.Discarded]);
    }

    /// <summary>
    /// Ensure a rehearsal or branch can be merged: a rehearsal only when it was registered to allow it, a branch while it
    /// is open - active, expiring, or expired within its grace period.
    /// </summary>
    /// <param name="branch">The <see cref="BranchDescriptor"/>.</param>
    /// <param name="now">The time of the merge.</param>
    /// <exception cref="RehearsalMergeNotAllowed">The rehearsal was not registered to allow merging.</exception>
    /// <exception cref="BranchIsNotOpen">The branch has ended.</exception>
    public static void EnsureMergeable(BranchDescriptor branch, DateTimeOffset now)
    {
        if (branch.IsRehearsal)
        {
            if (!branch.AllowMerge)
            {
                throw new RehearsalMergeNotAllowed(branch.Name);
            }

            EnsureOpen(branch);
            return;
        }

        var status = StatusAt(branch, now);
        if (!status.IsOpen())
        {
            throw new BranchIsNotOpen(branch.Name, branch.Id, status);
        }
    }

    /// <summary>
    /// Merge a rehearsal or branch, which ends it.
    /// </summary>
    /// <param name="branch">The <see cref="BranchDescriptor"/>.</param>
    /// <param name="now">The time of the merge.</param>
    /// <returns>The <see cref="BranchTransition"/>, ending with <see cref="BranchStatus.Merged"/>.</returns>
    /// <exception cref="RehearsalMergeNotAllowed">The rehearsal was not registered to allow merging.</exception>
    /// <exception cref="BranchIsNotOpen">The branch has ended.</exception>
    public static BranchTransition Merge(BranchDescriptor branch, DateTimeOffset now)
    {
        var advanced = branch.IsRehearsal ? new(branch, []) : Advance(branch, now);
        EnsureMergeable(advanced.Branch, now);
        return new(advanced.Branch with { Status = BranchStatus.Merged, LastChanged = now }, [.. advanced.Entered, BranchStatus.Merged]);
    }

    /// <summary>
    /// Ensure events can be appended to a branch at a given time.
    /// </summary>
    /// <param name="branch">The <see cref="BranchDescriptor"/>.</param>
    /// <param name="now">The current time.</param>
    /// <exception cref="BranchIsReadOnly">The branch has expired or ended.</exception>
    public static void EnsureWritable(BranchDescriptor branch, DateTimeOffset now)
    {
        var status = StatusAt(branch, now);
        if (!status.IsWritable())
        {
            throw new BranchIsReadOnly(branch.Name, branch.Id, status);
        }
    }

    static void EnsureOpen(BranchDescriptor branch)
    {
        if (!branch.Status.IsOpen())
        {
            throw new BranchIsNotOpen(branch.Name, branch.Id, branch.Status);
        }
    }
}
