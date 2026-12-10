// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Namespaces;

/// <summary>
/// Decides which listed namespaces are admitted, given their lifecycles.
/// </summary>
public static class NamespaceAdmission
{
    /// <summary>Gets whether a lifecycle admits its namespace.</summary>
    /// <param name="lifecycle">The lifecycle, or null for a namespace that has none.</param>
    /// <returns>True without a lifecycle, or while it is preparing or open.</returns>
    public static bool Admits(NamespaceLifecycle? lifecycle) =>
        lifecycle is null or { Status: NamespaceLifecycleStatus.Preparing or NamespaceLifecycleStatus.Open };

    /// <summary>Keeps the listed namespaces whose lifecycle admits them.</summary>
    /// <param name="listed">The listed namespaces.</param>
    /// <param name="lifecycles">The lifecycle storage of the same event store.</param>
    /// <returns>The admitted namespaces.</returns>
    /// <remarks>
    /// The listing must be read before the lifecycles. Removal records its intent before it touches the listing, so a
    /// namespace listed when the listing was read and being removed by then is always seen as not admitted.
    /// </remarks>
    public static async Task<IEnumerable<NamespaceState>> Admitted(IEnumerable<NamespaceState> listed, INamespaceLifecycleStorage lifecycles)
    {
        var admitted = new List<NamespaceState>();
        foreach (var entry in listed)
        {
            if (Admits(await lifecycles.Get(entry.Name))) admitted.Add(entry);
        }
        return admitted;
    }
}
