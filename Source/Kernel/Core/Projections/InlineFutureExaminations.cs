// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections;

/// <summary>
/// Limits how long one grain call examines futures that hold their content. The grain answers nothing else in the meantime.
/// </summary>
/// <param name="clock">The clock that measures the examinations.</param>
internal sealed class InlineFutureExaminations(TimeProvider clock)
{
    static readonly TimeSpan _maxDuration = TimeSpan.FromSeconds(5);

    TimeSpan _duration;

    bool _isStopped;

    /// <summary>Gets a value indicating whether an examination failed. The next one would most likely fail as well.</summary>
    internal bool HasFailed { get; private set; }

    /// <summary>Gets a value indicating whether the call may examine another future.</summary>
    internal bool CanContinue => !HasFailed && !_isStopped && _duration < _maxDuration;

    /// <summary>Examines no more futures in this call, because the result of an examination could not be written.</summary>
    internal void Stop() => _isStopped = true;

    /// <summary>Runs one examination and records its duration and whether it failed.</summary>
    /// <param name="examine">The examination to run.</param>
    /// <returns>The examination, or null when the future is no longer stored.</returns>
    internal async Task<InlineFutureExamination?> Run(Func<Task<InlineFutureExamination?>> examine)
    {
        var started = clock.GetTimestamp();
        try
        {
            return await examine();
        }
        catch
        {
            HasFailed = true;
            throw;
        }
        finally
        {
            _duration += clock.GetElapsedTime(started);
        }
    }
}
