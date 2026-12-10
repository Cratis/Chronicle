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
    /// Reads the window from two separate queries that need not see the same state. The newest terminal rows are read
    /// first, then the current rows; a row that appears in both (re-armed or completed between the reads) is taken
    /// from the current rows once, and the terminal read is widened so a shadowed row never costs the window a slot.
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
        var fetch = limit;
        var terminal = await newestTerminal(fetch);
        var currentRows = await current();
        var currentIds = currentRows.Select(occurrence => occurrence.Id).ToHashSet();
        while (true)
        {
            var shadowed = terminal.Count(occurrence => currentIds.Contains(occurrence.Id));
            if (shadowed == 0 || terminal.Count < fetch || terminal.Count - shadowed >= limit)
            {
                break;
            }

            fetch = Math.Max(fetch + 1, limit + shadowed);
            terminal = await newestTerminal(fetch);
        }

        return Select(currentRows.Concat(terminal).DistinctBy(occurrence => occurrence.Id), limit, tieBreaker);
    }
}
