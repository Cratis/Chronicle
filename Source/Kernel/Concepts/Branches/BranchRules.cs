// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches;

/// <summary>
/// The rules for what a branch can be started from.
/// </summary>
/// <remarks>
/// A branch is started from main or from a rehearsal, never from another branch. A rehearsal is always forked from
/// main (<see cref="BranchDescriptor.ForRehearsal"/> takes no origin), so a rehearsal on a rehearsal cannot be expressed.
/// </remarks>
public static class BranchRules
{
    /// <summary>
    /// Ensure a branch can be started from an origin.
    /// </summary>
    /// <param name="origin">The <see cref="BranchOrigin"/> asked for.</param>
    /// <param name="originEntries">The open catalog entries named like the origin; ignored when the origin is main.</param>
    /// <exception cref="BranchOnBranchNotAllowed">The origin is a branch.</exception>
    /// <exception cref="UnknownBranchOrigin">The origin is not main and no rehearsal by that name is open.</exception>
    public static void EnsureCanStartFrom(BranchOrigin origin, IEnumerable<BranchDescriptor> originEntries)
    {
        if (origin.IsMain)
        {
            return;
        }

        var entries = originEntries.Where(entry => entry.Status.IsOpen()).ToArray();
        if (entries.Any(entry => entry.IsRehearsal && entry.Name.Value.Equals(origin.Value, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        if (entries.Any(entry => !entry.IsRehearsal))
        {
            throw new BranchOnBranchNotAllowed(origin);
        }

        throw new UnknownBranchOrigin(origin);
    }

    /// <summary>
    /// Check whether an event sequence is branched: every event sequence of a namespace is, except the outbox and the
    /// inboxes, which exchange events between event stores and stay on main.
    /// </summary>
    /// <param name="eventSequenceId">The <see cref="EventSequences.EventSequenceId"/> to check.</param>
    /// <returns>True if a rehearsal or branch has its own copy of the event sequence.</returns>
    public static bool IsBranched(EventSequences.EventSequenceId eventSequenceId) =>
        eventSequenceId != EventSequences.EventSequenceId.Outbox &&
        eventSequenceId != EventSequences.EventSequenceId.Inbox &&
        !eventSequenceId.Value.StartsWith(EventSequences.EventSequenceId.InboxPrefix, StringComparison.Ordinal);

    /// <summary>
    /// Ensure an event sequence can be appended to from a rehearsal or a branch.
    /// </summary>
    /// <param name="eventSequenceId">The <see cref="EventSequences.EventSequenceId"/> appended to.</param>
    /// <param name="scope">The <see cref="BranchScope"/> appending.</param>
    /// <exception cref="EventSequenceIsNotBranched">The event sequence stays on main.</exception>
    public static void EnsureBranched(EventSequences.EventSequenceId eventSequenceId, BranchScope scope)
    {
        if (!IsBranched(eventSequenceId))
        {
            throw new EventSequenceIsNotBranched(eventSequenceId, scope);
        }
    }
}
