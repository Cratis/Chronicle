// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Opts a reactor in to running in every branch with a given name.
/// </summary>
/// <remarks>
/// Reactors run in rehearsals like they run in production, but a branch is for trying things out without effects, so no
/// reactor runs in a branch unless it opts in for the name of the branch. Add the attribute once per branch name.
/// </remarks>
/// <param name="name">The <see cref="BranchName"/> the reactor runs in.</param>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class RunsInBranchAttribute(string name) : Attribute
{
    /// <summary>
    /// Gets the <see cref="BranchName"/> the reactor runs in.
    /// </summary>
    public BranchName Name { get; } = name;

    /// <summary>
    /// Check whether a reactor runs in branches with a given name.
    /// </summary>
    /// <param name="reactorType">The type of the reactor.</param>
    /// <param name="branch">The <see cref="BranchName"/> of the branch.</param>
    /// <returns>True if the reactor opted in for the branch name.</returns>
    public static bool RunsIn(Type reactorType, BranchName branch) =>
        reactorType.GetCustomAttributes(typeof(RunsInBranchAttribute), inherit: false)
            .Cast<RunsInBranchAttribute>()
            .Any(attribute => string.Equals(attribute.Name.Value, branch.Value, StringComparison.Ordinal));
}
