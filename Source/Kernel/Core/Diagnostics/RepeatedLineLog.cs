// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Diagnostics;

/// <summary>
/// Counts identical log entries without exceptions after writing the first in each window.
/// </summary>
/// <param name="window">How long to count repeats before writing the next occurrence.</param>
/// <param name="timeProvider">The clock that determines when a window ends.</param>
/// <param name="maxLines">The maximum number of distinct lines retained.</param>
/// <param name="maxRetainedBytes">The retained-size budget for keys and rendered text.</param>
internal sealed class RepeatedLineLog(
    TimeSpan window,
    TimeProvider timeProvider,
    int maxLines = RepeatedLineLog.DefaultMaxLines,
    int maxRetainedBytes = RepeatedLineLog.DefaultMaxRetainedBytes)
{
    /// <summary>
    /// The default window length in seconds.
    /// </summary>
    internal const int DefaultWindowSeconds = 60;

    /// <summary>
    /// The default maximum number of distinct lines retained.
    /// </summary>
    internal const int DefaultMaxLines = 1024;

    /// <summary>
    /// The maximum combined number of characters in a key and its rendered message.
    /// </summary>
    internal const int MaxEntryCharacters = 4096;

    /// <summary>
    /// The default retained-size budget in bytes.
    /// </summary>
    internal const int DefaultMaxRetainedBytes = 1024 * 1024;

    readonly ConcurrentDictionary<RepeatedLineKey, Counter> _counters = new();
    readonly Lock _reservation = new();
    int _retainedBytes;

    /// <summary>
    /// Gets the counting window.
    /// </summary>
    public TimeSpan Window => window;

    /// <summary>
    /// Gets a value indicating whether identical lines are counted.
    /// </summary>
    public bool IsEnabled => window > TimeSpan.Zero;

    /// <summary>
    /// Determines whether to write the entry or count it in the current window.
    /// </summary>
    /// <param name="key">The structured identity of the entry.</param>
    /// <param name="renderedMessage">The original text to include in the summary if the entry is tracked.</param>
    /// <returns>Whether to write the entry, with the previous window's summary if this entry ended it.</returns>
    public (bool Write, Summary? Ended) ShouldWrite(RepeatedLineKey key, string renderedMessage)
    {
        if (!IsEnabled || renderedMessage.Length > MaxEntryCharacters - key.Characters)
        {
            return (true, null);
        }

        var bytes = key.RetainedBytes + RepeatedLineKey.StringOverheadBytes + (renderedMessage.Length * sizeof(char));
        while (true)
        {
            var counter = CounterFor(key, renderedMessage, bytes, out var added);
            if (counter is null || added)
            {
                return (true, null);
            }

            lock (counter)
            {
                if (counter.Removed)
                {
                    continue;
                }

                var now = timeProvider.GetUtcNow();
                if (!HasEnded(counter, now))
                {
                    counter.Suppressed++;
                    return (false, null);
                }

                // A new entry can arrive before the timer polls. Hand off the old count and full message now,
                // rather than keeping a queue of past windows or combining different windows' messages.
                var ended = counter.Take(key);
                ReopenWindow(key, counter, now, renderedMessage, bytes);

                return (true, ended);
            }
        }
    }

    /// <summary>
    /// Removes expired counters and returns the summaries that need to be reported.
    /// </summary>
    /// <param name="includeRunningWindows">Whether to remove and report still-running counters too.</param>
    /// <returns>Summaries of windows with suppressed occurrences.</returns>
    public IReadOnlyList<Summary> TakeEnded(bool includeRunningWindows = false)
    {
        var ended = new List<Summary>();
        var now = timeProvider.GetUtcNow();
        foreach (var (key, counter) in _counters)
        {
            lock (counter)
            {
                if (counter.Removed || !IsReadyToReport(counter, now, includeRunningWindows))
                {
                    continue;
                }

                if (counter.Take(key) is { } summary)
                {
                    ended.Add(summary);
                }

                lock (_reservation)
                {
                    Remove(key, counter);
                }
            }
        }

        return ended;
    }

    Counter? CounterFor(RepeatedLineKey key, string message, int bytes, out bool added)
    {
        added = false;
        if (_counters.TryGetValue(key, out var counter))
        {
            return counter;
        }

        lock (_reservation)
        {
            if (_counters.TryGetValue(key, out counter))
            {
                return counter;
            }

            if (_counters.Count >= maxLines || bytes > maxRetainedBytes - _retainedBytes)
            {
                return null;
            }

            counter = new(timeProvider.GetUtcNow(), message, bytes);
            _retainedBytes += bytes;
            _counters[key] = counter;
            added = true;
            return counter;
        }
    }

    bool HasEnded(Counter counter, DateTimeOffset now) => now - counter.Started >= window;

    bool IsReadyToReport(Counter counter, DateTimeOffset now, bool includeRunningWindows) =>
        includeRunningWindows || HasEnded(counter, now);

    void ReopenWindow(RepeatedLineKey key, Counter counter, DateTimeOffset now, string message, int bytes)
    {
        lock (_reservation)
        {
            var extraBytes = bytes - counter.Bytes;
            if (extraBytes > maxRetainedBytes - _retainedBytes)
            {
                Remove(key, counter);
                return;
            }

            _retainedBytes += extraBytes;
            counter.Started = now;
            counter.Bytes = bytes;
            counter.Message = message;
        }
    }

    /// <summary>
    /// Removes the counter and releases its size reservation. The caller owns both locks.
    /// </summary>
    /// <param name="key">The identity of the tracked line.</param>
    /// <param name="counter">The counter being removed.</param>
    void Remove(RepeatedLineKey key, Counter counter)
    {
        _counters.TryRemove(key, out _);
        counter.Removed = true;
        _retainedBytes -= counter.Bytes;
    }

    /// <summary>
    /// The number of suppressed occurrences of one line in one window.
    /// </summary>
    /// <param name="Category">The original category.</param>
    /// <param name="Level">The original level.</param>
    /// <param name="Message">The full rendered message from the first entry.</param>
    /// <param name="Suppressed">The number of later occurrences not written.</param>
    public readonly record struct Summary(string Category, LogLevel Level, string Message, long Suppressed);

    sealed class Counter(DateTimeOffset started, string message, int bytes)
    {
        public DateTimeOffset Started { get; set; } = started;

        public string Message { get; set; } = message;

        public int Bytes { get; set; } = bytes;

        public long Suppressed { get; set; }

        public bool Removed { get; set; }

        public Summary? Take(RepeatedLineKey key)
        {
            if (Suppressed == 0)
            {
                return null;
            }

            var summary = new Summary(key.Category, key.Level, Message, Suppressed);
            Suppressed = 0;
            return summary;
        }
    }
}
