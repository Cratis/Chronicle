// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;

namespace Cratis.Chronicle.Observation.for_Observer.given;

/// <summary>
/// Runs work one turn at a time on the calling thread, the way interleaving calls share a grain activation. A spec decides
/// when turns run, so it knows how far each call has come without relying on time.
/// </summary>
public class grain_turns : TaskScheduler
{
    static readonly TimeSpan _bound = TimeSpan.FromSeconds(10);
    readonly BlockingCollection<Task> _turns = [];

    /// <summary>
    /// Queues a call to the grain without running any of it.
    /// </summary>
    /// <param name="call">The call to make.</param>
    /// <returns>The task representing the call.</returns>
    public Task Call(Func<Task> call) => Task.Factory.StartNew(call, CancellationToken.None, TaskCreationOptions.None, this).Unwrap();

    /// <summary>
    /// Runs turns until every call is waiting for something outside the grain.
    /// </summary>
    public void RunUntilIdle() => WithoutSynchronizationContext(() =>
    {
        while (_turns.TryTake(out var turn)) TryExecuteTask(turn);
    });

    /// <summary>
    /// Runs turns until the given calls have completed, and observes their outcome.
    /// </summary>
    /// <param name="calls">The calls to complete.</param>
    public void Complete(params Task[] calls) => WithoutSynchronizationContext(() =>
    {
        var all = Task.WhenAll(calls);
        using var bound = new CancellationTokenSource(_bound);
        while (!all.IsCompleted)
        {
            if (_turns.TryTake(out var turn, 10)) TryExecuteTask(turn);
            bound.Token.ThrowIfCancellationRequested();
        }

        all.GetAwaiter().GetResult();
    });

    /// <inheritdoc/>
    protected override void QueueTask(Task task) => _turns.Add(task);

    /// <inheritdoc/>
    protected override bool TryExecuteTaskInline(Task task, bool taskWasPreviouslyQueued) => false;

    /// <inheritdoc/>
    protected override IEnumerable<Task> GetScheduledTasks() => _turns.ToArray();

    static void WithoutSynchronizationContext(Action action)
    {
        // An await prefers the synchronization context over the scheduler, which would take continuations off the turns.
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        try
        {
            action();
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }
}
