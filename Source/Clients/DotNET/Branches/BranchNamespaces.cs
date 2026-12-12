// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Branches;

/// <summary>
/// The rules for the namespaces rehearsals and branches are addressed as.
/// </summary>
/// <remarks>
/// The kernel keeps a rehearsal or branch as a namespace of its own: '{namespace}~{rehearsal}' for a rehearsal and
/// '{namespace}~{main or rehearsal}~{branch}' for a branch. The kernel reports the namespace of a branch; the namespace of a
/// rehearsal follows from its name.
/// </remarks>
internal static class BranchNamespaces
{
    /// <summary>
    /// The separator between a namespace and its rehearsal and branch.
    /// </summary>
    internal const char Separator = '~';

    /// <summary>
    /// Get the namespace a rehearsal of a namespace is addressed as.
    /// </summary>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/> the rehearsal belongs to.</param>
    /// <param name="rehearsal">The <see cref="RehearsalName"/>.</param>
    /// <returns>The <see cref="EventStoreNamespaceName"/> of the rehearsal.</returns>
    internal static EventStoreNamespaceName ForRehearsal(EventStoreNamespaceName @namespace, RehearsalName rehearsal) =>
        $"{@namespace.Value}{Separator}{RehearsalName.EnsureValid(rehearsal).Value.ToLowerInvariant()}";

    /// <summary>
    /// Check whether a namespace addresses a branch.
    /// </summary>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/> to check.</param>
    /// <returns>True if the namespace is a branch, of main or of a rehearsal.</returns>
    internal static bool IsBranch(EventStoreNamespaceName @namespace) =>
        @namespace?.Value?.Split(Separator).Length == 3;
}
