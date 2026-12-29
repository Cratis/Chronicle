// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql;

/// <summary>
/// A signal that a table changed, which a live query arms before it reads and waits on afterwards.
/// </summary>
/// <remarks>
/// A change that arrives while the live query reads is kept, so the wait that follows the read ends at once instead of
/// missing it.
/// </remarks>
internal sealed class ChangeSignal
{
    readonly Lock _lock = new();
    TaskCompletionSource _changed = New();

    /// <summary>
    /// Forgets earlier changes. Call before reading, since the read observes them.
    /// </summary>
    internal void Arm()
    {
        lock (_lock)
        {
            if (_changed.Task.IsCompleted)
            {
                _changed = New();
            }
        }
    }

    /// <summary>
    /// Records that the table changed.
    /// </summary>
    internal void Set()
    {
        lock (_lock)
        {
            _changed.TrySetResult();
        }
    }

    /// <summary>
    /// Waits for a change, or for the timeout to pass.
    /// </summary>
    /// <param name="timeout">How long to wait.</param>
    /// <param name="timeProvider">The time provider for the timeout.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>A task that completes on a change or the timeout.</returns>
    /// <exception cref="OperationCanceledException">The wait was cancelled.</exception>
    internal async Task WaitForChange(TimeSpan timeout, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        Task changed;
        lock (_lock)
        {
            changed = _changed.Task;
        }

        try
        {
            await changed.WaitAsync(timeout, timeProvider, cancellationToken);
        }
        catch (TimeoutException)
        {
            // Nothing signalled within the timeout, which is the cue to read anyway.
        }
    }

    static TaskCompletionSource New() => new(TaskCreationOptions.RunContinuationsAsynchronously);
}
