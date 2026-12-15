// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.ReadModels.for_ReadModelReactors;

public class when_the_pending_queue_is_full : given.watched_reactors
{
    readonly TaskCompletionSource _firstStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _releaseFirst = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _attemptingThird = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _producerReturned = new(TaskCreationOptions.RunContinuationsAsynchronously);
    bool _producerBlocked;

    protected override ReadModelReactorOptions Options => new() { MaxConcurrency = 1, MaxPendingInvocations = 1 };

    protected override async Task Handle(ReadModelChangeType changeType, EventContext context)
    {
        if (context.EventSourceId.Value == "first")
        {
            _firstStarted.SetResult();
            await _releaseFirst.Task;
        }
    }

    async Task Because()
    {
        var producer = new Thread(ProducePendingChanges) { IsBackground = true };
        try
        {
            Emit(ReadModelChangeType.Modified, "first");
            await _firstStarted.Task.WaitAsync(TimeSpan.FromSeconds(10));
            producer.Start();
            await _attemptingThird.Task.WaitAsync(TimeSpan.FromSeconds(10));

            // Capacity cannot change while the first handler is held. Observe the producer parked inside
            // OnNext, rather than sampling whether a concurrently scheduled call has returned yet.
            var observed = SpinWait.SpinUntil(
                () => _producerReturned.Task.IsCompleted || producer.ThreadState.HasFlag(ThreadState.WaitSleepJoin),
                TimeSpan.FromSeconds(10));
            _producerBlocked = observed && !_producerReturned.Task.IsCompleted;
        }
        finally
        {
            _releaseFirst.TrySetResult();
        }

        await _producerReturned.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await WaitForInvocations(3);
    }

    [Fact] void should_block_the_producer_and_deliver_each_change_once() =>
        (_producerBlocked, string.Join(',', _contexts.Select(context => context.EventSourceId.Value))).ShouldEqual((true, "first,second,third"));

    void ProducePendingChanges()
    {
        try
        {
            Emit(ReadModelChangeType.Modified, "second");
            _attemptingThird.SetResult();
            Emit(ReadModelChangeType.Modified, "third");
            _producerReturned.SetResult();
        }
        catch (Exception exception)
        {
            _attemptingThird.TrySetException(exception);
            _producerReturned.SetException(exception);
        }
    }
}
