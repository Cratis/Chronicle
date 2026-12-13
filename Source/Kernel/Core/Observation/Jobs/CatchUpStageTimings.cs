// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Observation.Jobs;

/// <summary>
/// Measures how a job step splits its time between reading pages from storage and delivering them.
/// </summary>
/// <param name="onCompleted">Called once, when the step ends, with the totals.</param>
internal sealed class CatchUpStageTimings(Action<CatchUpStageTotals> onCompleted) : IDisposable
{
    readonly long _started = Stopwatch.GetTimestamp();
    long _readTicks;
    int _pages;
    long _events;

    /// <summary>
    /// Moves the cursor to the next page, adding the time spent to the read total.
    /// </summary>
    /// <param name="cursor">The cursor to advance.</param>
    /// <returns>True if a page was read; false at the end.</returns>
    public async Task<bool> MoveNext(IEventCursor cursor)
    {
        var start = Stopwatch.GetTimestamp();
        var hasPage = await cursor.MoveNext();
        _readTicks += Stopwatch.GetTimestamp() - start;
        if (hasPage)
        {
            _pages++;
            _events += cursor.Current.Count();
        }

        return hasPage;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        var total = Stopwatch.GetTimestamp() - _started;
        var read = Math.Min(_readTicks, total);
        onCompleted(new CatchUpStageTotals(
            Stopwatch.GetElapsedTime(0, read).TotalMilliseconds,
            Stopwatch.GetElapsedTime(0, total - read).TotalMilliseconds,
            _pages,
            _events));
    }
}
