// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Checks that rehearsal cleanup cannot address an unsuffixed or nested production namespace.
/// </summary>
internal static class RehearsalDiscardScope
{
    /// <summary>
    /// Get the namespace addressed by a valid, suffixed rehearsal scope.
    /// </summary>
    /// <param name="scope">The proposed discard scope.</param>
    /// <returns>The suffixed namespace.</returns>
    /// <exception cref="UnsafeRehearsalDiscardTarget">The scope cannot safely identify a rehearsal namespace.</exception>
    internal static EventStoreNamespaceName EnsureSuffixed(BranchScope scope)
    {
        if (!scope.IsRehearsal || !RehearsalName.IsValid(scope.Rehearsal?.Value) || scope.Suffix.IsNone || BranchScope.IsScoped(scope.Namespace))
        {
            throw new UnsafeRehearsalDiscardTarget("a rehearsal scope with a non-empty suffix is required");
        }

        return scope.ScopedNamespace;
    }
}
