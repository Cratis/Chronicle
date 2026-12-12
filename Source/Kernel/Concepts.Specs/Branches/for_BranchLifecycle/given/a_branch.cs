// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches.for_BranchLifecycle.given;

public class a_branch : Specification
{
    protected static readonly DateTimeOffset Started = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    protected BranchDescriptor _branch;

    /// <summary>
    /// A ten hour lease with five hours of grace: Expiring from hour 8, Expired from hour 10, Purged from hour 15.
    /// </summary>
    void Establish() => _branch = BranchDescriptor.ForBranch(
        "Simulation",
        "run-1",
        BranchOrigin.Main,
        41UL,
        [],
        new(TimeSpan.FromHours(10), TimeSpan.FromHours(5)),
        Started);
}
