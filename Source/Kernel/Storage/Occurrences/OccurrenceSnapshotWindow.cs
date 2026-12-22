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

    /// <summary>
    /// Reads the window from separate queries that need not see the same state. The newest terminal rows are read on
    /// both sides of the current rows, and each identity is taken from its latest read: a row that finishes before the
    /// current read is in the second terminal read, and a row re-armed after the first terminal read is in the current
    /// read. The second terminal read fills every terminal slot, so a re-armed row never costs the window one.
    /// </summary>
    /// <param name="newestTerminal">Reads at most the given number of newest terminal rows.</param>
    /// <param name="current">Reads every non-terminal row and any terminal row that cannot be ranked by the provider.</param>
    /// <param name="limit">The maximum number of terminal rows; must be positive.</param>
    /// <param name="tieBreaker">The provider's stable sort key, or null to use the occurrence identity.</param>
    /// <returns>The selected occurrences, each identity at most once.</returns>
    public static async Task<Occurrence[]> Read(
        Func<int, Task<IReadOnlyList<Occurrence>>> newestTerminal,
        Func<Task<IReadOnlyList<Occurrence>>> current,
        int limit,
        Func<Occurrence, string>? tieBreaker = null)
    {
        var before = await newestTerminal(limit);
        var currentRows = await current();
        var after = await newestTerminal(limit);
        var afterIds = after.Select(occurrence => occurrence.Id).ToHashSet();
        var currentIds = currentRows.Select(occurrence => occurrence.Id).ToHashSet();

        // A row only the first terminal read saw was either ranked out by newer terminal rows, which the bound drops again,
        // or re-armed after the current read, which keeps it visible until the next read instead of missing it.
        var latest = after
            .Concat(currentRows.Where(occurrence => !afterIds.Contains(occurrence.Id)))
            .Concat(before.Where(occurrence => !afterIds.Contains(occurrence.Id) && !currentIds.Contains(occurrence.Id)));
        return Select(latest, limit, tieBreaker);
    }
}
