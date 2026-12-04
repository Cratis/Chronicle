// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections;

/// <summary>
/// One generation of the connect lock: the lock itself and what is known about the attempt holding it.
/// </summary>
/// <remarks>
/// Whether the holder starts its attempt and whether a waiter retires the generation as stuck are decided under one
/// lock, so exactly one of them wins: a holder that resumes after its generation was retired does not start, and a
/// generation whose holder has just started is never retired as one that never did (#6550).
/// </remarks>
internal sealed class ConnectGate : IDisposable
{
    const long NotSeen = -1;

    readonly Lock _state = new();
    long _attemptStarted = NotSeen;
    long _heldWithoutAttemptSince = NotSeen;
    bool _retired;

    /// <summary>
    /// Gets the lock callers take to make an attempt.
    /// </summary>
    public SemaphoreSlim Semaphore { get; } = new(1, 1);

    /// <summary>
    /// Records that the holder starts its attempt now, unless the generation was retired while it waited to run.
    /// </summary>
    /// <param name="timeProvider">The <see cref="TimeProvider"/> the attempt is timed by.</param>
    /// <returns>True if the attempt may start; false if the generation was retired.</returns>
    public bool TryStartAttempt(TimeProvider timeProvider)
    {
        lock (_state)
        {
            if (_retired)
            {
                return false;
            }

            _attemptStarted = timeProvider.GetTimestamp();
            _heldWithoutAttemptSince = NotSeen;
            return true;
        }
    }

    /// <summary>
    /// Records that the holder's attempt is over.
    /// </summary>
    public void FinishAttempt()
    {
        lock (_state)
        {
            _attemptStarted = NotSeen;
            _heldWithoutAttemptSince = NotSeen;
        }
    }

    /// <summary>
    /// Gets whether the generation has been retired.
    /// </summary>
    public bool IsRetired
    {
        get
        {
            lock (_state)
            {
                return _retired;
            }
        }
    }

    /// <summary>
    /// Retires the generation when its holder has held it for longer than it can legitimately take.
    /// </summary>
    /// <param name="timeProvider">The <see cref="TimeProvider"/> the attempt is timed by.</param>
    /// <param name="attemptBound">How long a started attempt may hold the lock.</param>
    /// <param name="withoutAttemptBound">How long the lock may be held by a caller that has not started its attempt.</param>
    /// <returns>How long it has been held when it was retired by this call; null when it was not.</returns>
    /// <remarks>
    /// A caller seeing the lock held with no attempt started only starts that clock: being handed the lock and starting
    /// is ordinarily immediate, so a holder that has not started after the bound never got to run.
    /// </remarks>
    public TimeSpan? RetireIfStuck(TimeProvider timeProvider, TimeSpan attemptBound, TimeSpan withoutAttemptBound)
    {
        lock (_state)
        {
            if (_retired)
            {
                return null;
            }

            long since;
            TimeSpan bound;
            if (_attemptStarted != NotSeen)
            {
                since = _attemptStarted;
                bound = attemptBound;
            }
            else
            {
                if (Semaphore.CurrentCount > 0)
                {
                    _heldWithoutAttemptSince = NotSeen;
                    return null;
                }

                if (_heldWithoutAttemptSince == NotSeen)
                {
                    _heldWithoutAttemptSince = timeProvider.GetTimestamp();
                }

                since = _heldWithoutAttemptSince;
                bound = withoutAttemptBound;
            }

            var elapsed = timeProvider.GetElapsedTime(since);
            if (elapsed < bound)
            {
                return null;
            }

            _retired = true;
            return elapsed;
        }
    }

    /// <inheritdoc/>
    public void Dispose() => Semaphore.Dispose();
}
