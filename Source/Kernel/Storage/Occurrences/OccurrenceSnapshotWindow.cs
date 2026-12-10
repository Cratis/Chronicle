// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Occurrences;

/// <summary>
/// Selects the snapshot window from live rows and candidate terminal rows.
/// </summary>
public static class OccurrenceSnapshotWindow
{
    /// <summary>
    /// Keeps all non-terminal rows and the most recent terminal rows by due or recording time.
    /// </summary>
    /// <param name="occurrences">The candidate rows for one trigger.</param>
    /// <param name="limit">The maximum number of terminal rows.</param>
    /// <param name="tieBreaker">The provider's stable sort key, or null to use the occurrence identity.</param>
    /// <returns>The selected occurrences.</returns>
    public static Occurrence[] Select(IEnumerable<Occurrence> occurrences, int limit, Func<Occurrence, string>? tieBreaker = null)
    {
        var byTerminal = occurrences.ToLookup(occurrence => occurrence.State is OccurrenceState.Completed or OccurrenceState.Quarantined or OccurrenceState.Skipped);
        var terminal = byTerminal[true].OrderByDescending(OccurrenceClaimSelection.OrderOf)
            .ThenBy(tieBreaker ?? (occurrence => occurrence.Id.Value), StringComparer.Ordinal)
            .Take(limit);
        return [.. byTerminal[false], .. terminal];
    }
}
