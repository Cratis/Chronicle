// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Tracks how long the stored cursors of observers served by one queue have stayed unchanged.
/// </summary>
internal sealed class ObserverProgressWatch
{
    readonly Dictionary<ObserverId, (EventSequenceNumber Cursor, DateTimeOffset Since, DateTimeOffset? LastReported)> _progress = [];

    /// <summary>
    /// Records the current cursors, resetting elapsed time for new or changed cursors and forgetting missing observers.
    /// </summary>
    /// <param name="cursors">The stored cursors of observers served here.</param>
    /// <param name="now">When the cursors were sampled.</param>
    internal void Observe(IReadOnlyDictionary<ObserverId, EventSequenceNumber> cursors, DateTimeOffset now)
    {
        foreach (var id in _progress.Keys.Where(id => !cursors.ContainsKey(id)).ToArray())
        {
            _progress.Remove(id);
        }

        foreach (var (id, cursor) in cursors)
        {
            if (!_progress.TryGetValue(id, out var progress) || progress.Cursor != cursor)
            {
                _progress[id] = (cursor, now, null);
            }
        }
    }

    /// <summary>
    /// Finds cursors unchanged for at least the threshold and not reported within it, least recently reported first.
    /// </summary>
    /// <param name="now">When to check.</param>
    /// <param name="after">How long to wait before checking or repeating a report.</param>
    /// <returns>The ids due for a tail comparison.</returns>
    internal IEnumerable<ObserverId> DueForCheck(DateTimeOffset now, TimeSpan after) => _progress
        .Where(entry => now - entry.Value.Since >= after && (entry.Value.LastReported is not { } last || now - last >= after))
        .OrderBy(entry => entry.Value.LastReported)
        .Select(entry => entry.Key);

    /// <summary>
    /// Gets how long the observer's cursor has been unchanged without confirmation it is caught up.
    /// </summary>
    /// <param name="id">The observer.</param>
    /// <param name="now">When to measure.</param>
    /// <returns>The time without progress.</returns>
    internal TimeSpan TimeUnchanged(ObserverId id, DateTimeOffset now) => now - _progress[id].Since;

    /// <summary>
    /// Starts a new measurement after confirming there is nothing waiting for the observer.
    /// </summary>
    /// <param name="id">The observer.</param>
    /// <param name="now">When it was found up to date.</param>
    internal void ConfirmedUpToDate(ObserverId id, DateTimeOffset now) => _progress[id] = _progress[id] with { Since = now };

    /// <summary>
    /// Records an individual warning so repeats are throttled.
    /// </summary>
    /// <param name="id">The observer.</param>
    /// <param name="now">When it was reported.</param>
    internal void Reported(ObserverId id, DateTimeOffset now) => _progress[id] = _progress[id] with { LastReported = now };
}
