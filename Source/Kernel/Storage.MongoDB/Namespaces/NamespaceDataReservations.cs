// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Storage.MongoDB.Namespaces;

/// <summary>Probes new physical locations on the namespace's routed MongoDB deployment.</summary>
/// <param name="database">The event store database and namespace routes.</param>
/// <param name="lifecycles">The namespace lifecycle store.</param>
/// <param name="listing">The namespace listing.</param>
internal sealed class NamespaceDataReservations(IEventStoreDatabase database, INamespaceLifecycleStorage lifecycles, INamespaceStorage listing)
{
    /// <summary>Finds the first usable physical location above the persisted floor.</summary>
    /// <param name="name">The logical namespace.</param>
    /// <param name="floor">The previously reserved generation.</param>
    /// <returns>A free location, or null if the namespace cannot be separated.</returns>
    public async Task<NamespaceDataReservation?> Reserve(EventStoreNamespaceName name, long floor)
    {
        if (BranchScope.TryParse(name, out _) || floor == long.MaxValue) return null;
        if (database.ComposedCandidate(NamespaceDataLocation.Candidate(name, floor + 1)) is null) return null;
        var databases = await database.GetNamespaceDatabaseInventory(name).ConfigureAwait(false);
        if (databases is null) return null;
        var listed = (await listing.GetAll().ConfigureAwait(false)).Select(entry => entry.Name.Value).ToArray();
        for (var generation = floor + 1; generation > 0; generation++)
        {
            var candidate = NamespaceDataLocation.Candidate(name, generation);
            var physical = database.ComposedCandidate(candidate);
            if (physical is null) return null;
            if (databases.Any(existing => Claims(existing, physical)) || listed.Any(existing => Claims(existing, candidate.Value))) continue;
            if (await lifecycles.Get(candidate).ConfigureAwait(false) is not null || await listing.IsListed(candidate).ConfigureAwait(false)) continue;
            return new(candidate.Value, generation);
        }
        return null;
    }

    static bool Claims(string existing, string candidate) => string.Equals(existing, candidate, StringComparison.OrdinalIgnoreCase) ||
        existing.StartsWith(candidate + BranchSuffix.Separator, StringComparison.OrdinalIgnoreCase);
}
