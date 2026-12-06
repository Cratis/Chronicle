// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text;

namespace Cratis.Chronicle.Services;

/// <summary>
/// Rate-limits log entries about refusals, so a client reconnecting in a loop or a flood of distinct callers cannot flood the log.
/// </summary>
/// <remarks>
/// Identical refusals are logged once per <see cref="Window"/>, and no more than <see cref="Budget"/> entries are logged per
/// window in total. Refusals that are not logged are counted and reported by the next entry that is. Keys are reduced to a fixed-size
/// hash and at most <see cref="Capacity"/> of them are tracked: a refusal that finds the table full is counted, never admitted by
/// discarding what is tracked. It is shared by everything that logs refusals, so register it as a singleton.
/// </remarks>
internal sealed class RefusalLogThrottle
{
    /// <summary>
    /// The number of distinct refusals tracked.
    /// </summary>
    internal const int Capacity = 1024;

    /// <summary>
    /// The number of entries logged per <see cref="Window"/>, whatever the refusals are.
    /// </summary>
    internal const int Budget = 30;

    /// <summary>
    /// The time during which identical refusals are logged once.
    /// </summary>
    internal static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    readonly Lock _lock = new();
    readonly Dictionary<ulong, Entry> _entries = [];
    DateTimeOffset _budgetStarted;
    int _budgetUsed;
    int _overflow;

    /// <summary>
    /// Decides whether a refusal should be logged.
    /// </summary>
    /// <param name="key">The key identifying identical refusals. It is hashed and never stored.</param>
    /// <param name="now">The current time.</param>
    /// <param name="suppressed">The number of refusals not logged since the last entry that was.</param>
    /// <returns>True if the refusal should be logged.</returns>
    internal bool ShouldLog(string key, DateTimeOffset now, out int suppressed)
    {
        var hash = BitConverter.ToUInt64(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
        lock (_lock)
        {
            StartWindow(now);
            var tracked = _entries.TryGetValue(hash, out var entry);
            if (tracked && now - entry!.LoggedAt < Window)
            {
                entry.Suppressed++;
                suppressed = 0;
                return false;
            }

            if (!HasBudgetFor(tracked, now))
            {
                Count(entry);
                suppressed = 0;
                return false;
            }

            _budgetUsed++;
            suppressed = _overflow + (entry?.Suppressed ?? 0);
            _overflow = 0;
            Track(hash, entry, now);
            return true;
        }
    }

    void StartWindow(DateTimeOffset now)
    {
        if (now - _budgetStarted < Window) return;
        _budgetStarted = now;
        _budgetUsed = 0;
    }

    bool HasBudgetFor(bool tracked, DateTimeOffset now) => _budgetUsed < Budget && (tracked || HasRoom(now));

    void Count(Entry? entry)
    {
        if (entry is null)
        {
            _overflow++;
            return;
        }

        entry.Suppressed++;
    }

    void Track(ulong hash, Entry? entry, DateTimeOffset now)
    {
        if (entry is null)
        {
            _entries[hash] = new(now);
            return;
        }

        entry.LoggedAt = now;
        entry.Suppressed = 0;
    }

    bool HasRoom(DateTimeOffset now)
    {
        if (_entries.Count < Capacity) return true;

        foreach (var expired in _entries.Where(_ => now - _.Value.LoggedAt >= Window).ToArray())
        {
            _overflow += expired.Value.Suppressed;
            _entries.Remove(expired.Key);
        }

        return _entries.Count < Capacity;
    }

    sealed class Entry(DateTimeOffset loggedAt)
    {
        public DateTimeOffset LoggedAt { get; set; } = loggedAt;

        public int Suppressed { get; set; }
    }
}
