// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches;

/// <summary>
/// Represents the outcome of applying a lifecycle rule to a branch.
/// </summary>
/// <param name="Branch">The <see cref="BranchDescriptor"/> after the rule was applied.</param>
/// <param name="Entered">Every <see cref="BranchStatus"/> the branch entered, in order; empty when nothing changed.</param>
/// <remarks>
/// Entering <see cref="BranchStatus.Active"/> means the lease was renewed.
/// </remarks>
public record BranchTransition(BranchDescriptor Branch, IReadOnlyList<BranchStatus> Entered)
{
    /// <summary>
    /// Gets a value indicating whether the rule changed anything.
    /// </summary>
    public bool HasChanges => Entered.Count > 0;
}
