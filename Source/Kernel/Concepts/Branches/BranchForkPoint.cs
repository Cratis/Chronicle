// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Concepts.Branches;

/// <summary>
/// Represents where an open branch forked from an origin: the point after which the origin's changes must not reach it.
/// </summary>
/// <param name="Scope">The <see cref="BranchScope"/> of the branch.</param>
/// <param name="ForkPoint">The last event of the origin the branch sees, in the origin's numbering; <see cref="EventSequenceNumber.Unavailable"/> when the origin was empty.</param>
/// <param name="ThroughRehearsal">Whether the branch sees the origin through a rehearsal: a branch of a rehearsal sees main only where the rehearsal has not changed an instance.</param>
[GenerateSerializer]
[Alias("Cratis.Chronicle.Concepts.Branches.BranchForkPoint")]
public record BranchForkPoint(
    [Id(0)] BranchScope Scope,
    [Id(1)] EventSequenceNumber ForkPoint,
    [Id(2)] bool ThroughRehearsal)
{
    /// <summary>
    /// Get the fork points of the open branches that fork from an origin.
    /// </summary>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/> the branches belong to.</param>
    /// <param name="branches">The <see cref="BranchDescriptor">entries</see> of the branch catalog.</param>
    /// <param name="origin">The <see cref="BranchOrigin"/> whose changes are about to be made.</param>
    /// <returns>The <see cref="BranchForkPoints"/>.</returns>
    /// <remarks>
    /// Main is the origin of its own branches and, for the instances a rehearsal has not changed, of the branches of every
    /// rehearsal; those see main as it was when they were started. A rehearsal is the origin of its own branches.
    /// </remarks>
    public static BranchForkPoints For(EventStoreNamespaceName @namespace, IEnumerable<BranchDescriptor> branches, BranchOrigin origin) =>
        new(branches
            .Where(branch => !branch.IsRehearsal && branch.Status.IsOpen())
            .Select(branch => ForOrigin(@namespace, branch, origin))
            .OfType<BranchForkPoint>());

    /// <summary>
    /// Check whether an event of the origin comes after the fork, so the branch must not see what it changes.
    /// </summary>
    /// <param name="eventSequenceNumber">The <see cref="EventSequenceNumber"/> of the event in the origin.</param>
    /// <returns>True if the event comes after the fork.</returns>
    public bool IsAfterFork(EventSequenceNumber eventSequenceNumber) =>
        eventSequenceNumber.IsActualValue && (!ForkPoint.IsActualValue || eventSequenceNumber.Value > ForkPoint.Value);

    static BranchForkPoint? ForOrigin(EventStoreNamespaceName @namespace, BranchDescriptor branch, BranchOrigin origin)
    {
        var scope = BranchScope.For(@namespace, branch);
        if (origin.IsMain)
        {
            return branch.Origin.IsMain
                ? new(scope, branch.ForkPoint, false)
                : new(scope, branch.MainForkPoint, true);
        }

        return !branch.Origin.IsMain && string.Equals(branch.Origin.Value, origin.Value, StringComparison.OrdinalIgnoreCase)
            ? new(scope, branch.ForkPoint, false)
            : null;
    }
}
