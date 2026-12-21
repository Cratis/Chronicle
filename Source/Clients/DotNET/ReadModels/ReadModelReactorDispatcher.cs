// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.ReadModels;

/// <summary>
/// Runs read model reactor invocations in key order with a bounded number of running and pending invocations.
/// </summary>
/// <param name="maxConcurrency">The maximum number of running invocations.</param>
/// <param name="maxPendingInvocations">The maximum number of pending invocations.</param>
/// <param name="pendingWaitTimeout">How long a producer waits for room before its invocation is admitted above the limit.</param>
/// <param name="logger">The <see cref="ILogger{T}"/> for logging.</param>
/// <param name="timeProvider">The <see cref="TimeProvider"/> measuring the wait.</param>
internal sealed class ReadModelReactorDispatcher(
    int maxConcurrency,
    int maxPendingInvocations,
    TimeSpan pendingWaitTimeout,
    ILogger<ReadModelReactors> logger,
    TimeProvider timeProvider) : IDisposable
{
    readonly object _sync = new();
    readonly Dictionary<Key, Queue<Invocation>> _invocations = [];
    readonly Queue<Key> _ready = [];
    int _running;
    int _pending;
    bool _stopped;
    bool _overLimit;

    /// <summary>
    /// Enqueues an invocation. Blocks the producer while the pending queue is full, for at most the wait timeout,
    /// then admits the invocation above the limit; only disposal discards work.
    /// </summary>
    /// <param name="key">The reactor, read model type and model key of the change.</param>
    /// <param name="dispatch">The invocation to run.</param>
    public void Enqueue(Key key, Func<Task> dispatch)
    {
        var warn = false;
        lock (_sync)
        {
            // Once an episode has timed out, admit without waiting until the queue drains below the limit again.
            if (!WaitForRoom())
            {
                // Open the episode and release the other waiting producers into it, so it warns only once.
                _overLimit = warn = true;
                Monitor.PulseAll(_sync);
            }

            if (_stopped)
            {
                return;
            }

            if (!_invocations.TryGetValue(key, out var queue))
            {
                _invocations.Add(key, queue = new());
                _ready.Enqueue(key);
            }

            queue.Enqueue(new(dispatch, ExecutionContext.Capture()));
            _pending++;
            ScheduleNext();
        }

        if (warn)
        {
            logger.ReadModelReactorQueueAdmittedOverLimit(maxPendingInvocations, pendingWaitTimeout);
        }
    }

    /// <summary>
    /// Releases blocked producers and discards pending work without waiting for running invocations.
    /// </summary>
    public void Dispose()
    {
        lock (_sync)
        {
            _stopped = true;
            _invocations.Clear();
            _ready.Clear();
            Monitor.PulseAll(_sync);
        }
    }

    bool WaitForRoom()
    {
        // Called under _sync. Returns false when the wait timed out with the queue still full and no episode open.
        var started = timeProvider.GetTimestamp();
        while (!_stopped && !_overLimit && _pending >= maxPendingInvocations)
        {
            if (pendingWaitTimeout == Timeout.InfiniteTimeSpan)
            {
                Monitor.Wait(_sync);
                continue;
            }

            var remaining = pendingWaitTimeout - timeProvider.GetElapsedTime(started);
            if (remaining <= TimeSpan.Zero)
            {
                return false;
            }

            Monitor.Wait(_sync, remaining);
        }

        return true;
    }

    void ScheduleNext()
    {
        // Called under _sync. Admission and completion each make at most one more key runnable.
        if (_running < maxConcurrency && _ready.TryDequeue(out var key))
        {
            _running++;
            _ = ObserverDeliveryScope.RunDetached(() => Run(key));
        }
    }

    Invocation? TakeInvocation(Key key)
    {
        lock (_sync)
        {
            if (_stopped)
            {
                return null;
            }

            var invocation = _invocations[key].Dequeue();
            if (--_pending == maxPendingInvocations - 1)
            {
                // Room again: end any over-limit episode and wake the producers waiting for it.
                _overLimit = false;
                Monitor.PulseAll(_sync);
            }

            return invocation;
        }
    }

    async Task Run(Key key)
    {
        try
        {
            if (TakeInvocation(key) is { } invocation)
            {
                await invocation.Run();
            }
        }
        finally
        {
            Complete(key);
        }
    }

    void Complete(Key key)
    {
        lock (_sync)
        {
            _running--;
            if (_stopped)
            {
                return;
            }

            if (_invocations[key].Count == 0)
            {
                _invocations.Remove(key);
            }
            else
            {
                _ready.Enqueue(key);
            }

            ScheduleNext();
        }
    }

    /// <summary>
    /// Identifies an ordered stream of invocations for a reactor and read model key.
    /// </summary>
    /// <param name="ReactorType">The type of reactor.</param>
    /// <param name="ReadModelType">The type of read model.</param>
    /// <param name="ModelKey">The key of the read model instance.</param>
    internal readonly record struct Key(Type ReactorType, Type ReadModelType, ReadModelKey ModelKey);

    sealed record Invocation(Func<Task> Dispatch, ExecutionContext? Context)
    {
        public Task Run()
        {
            if (Context is null)
            {
                return Dispatch();
            }

            // Restore this invocation's original producer context, not the context of the previous handler.
            Task? invocation = null;
            ExecutionContext.Run(Context, _ => invocation = Dispatch(), null);
            return invocation!;
        }
    }
}
