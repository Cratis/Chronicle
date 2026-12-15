// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation;

namespace Cratis.Chronicle.ReadModels;

/// <summary>
/// Runs read model reactor invocations in key order with a bounded number of running and pending invocations.
/// </summary>
/// <param name="maxConcurrency">The maximum number of running invocations.</param>
/// <param name="maxPendingInvocations">The maximum number of pending invocations.</param>
internal sealed class ReadModelReactorDispatcher(int maxConcurrency, int maxPendingInvocations) : IDisposable
{
    readonly object _sync = new();
    readonly Dictionary<Key, Queue<Invocation>> _invocations = [];
    readonly Queue<Key> _ready = [];
    int _running;
    int _pending;
    bool _stopped;

    /// <summary>
    /// Enqueues an invocation. Blocks the producer when the pending queue is full; only disposal discards work.
    /// </summary>
    /// <param name="key">The reactor, read model type and model key of the change.</param>
    /// <param name="dispatch">The invocation to run.</param>
    public void Enqueue(Key key, Func<Task> dispatch)
    {
        lock (_sync)
        {
            while (!_stopped && _pending == maxPendingInvocations)
            {
                Monitor.Wait(_sync);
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
            if (_pending-- == maxPendingInvocations)
            {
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
