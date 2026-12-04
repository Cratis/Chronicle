// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Services;

/// <summary>
/// Rate-limits log entries about repeated identical refusals, so a client reconnecting in a loop cannot flood the log.
/// </summary>
internal sealed class RefusalLogThrottle
{
    /// <summary>
    /// The number of distinct refusals tracked. The tracking starts over when it is exceeded.
    /// </summary>
    internal const int Capacity = 1024;

    /// <summary>
    /// The time during which identical refusals are logged once.
    /// </summary>
    internal static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    readonly Lock _lock = new();
    readonly Dictionary<string, Entry> _entries = [];

    /// <summary>
    /// Decides whether a refusal should be logged.
    /// </summary>
    /// <param name="key">The key identifying identical refusals.</param>
    /// <param name="now">The current time.</param>
    /// <param name="suppressed">The number of identical refusals skipped since the last entry that was logged.</param>
    /// <returns>True if the refusal should be logged.</returns>
    internal bool ShouldLog(string key, DateTimeOffset now, out int suppressed)
    {
        lock (_lock)
        {
            if (_entries.TryGetValue(key, out var entry))
            {
                if (now - entry.LoggedAt < Window)
                {
                    entry.Suppressed++;
                    suppressed = 0;
                    return false;
                }

                suppressed = entry.Suppressed;
                entry.LoggedAt = now;
                entry.Suppressed = 0;
                return true;
            }

            if (_entries.Count >= Capacity)
            {
                _entries.Clear();
            }

            _entries[key] = new(now);
            suppressed = 0;
            return true;
        }
    }

    sealed class Entry(DateTimeOffset loggedAt)
    {
        public DateTimeOffset LoggedAt { get; set; } = loggedAt;

        public int Suppressed { get; set; }
    }
}
