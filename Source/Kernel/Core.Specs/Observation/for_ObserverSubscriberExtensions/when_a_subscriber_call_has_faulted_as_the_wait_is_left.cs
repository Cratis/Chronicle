// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace Cratis.Chronicle.Observation.for_ObserverSubscriberExtensions;

public class when_a_subscriber_call_has_faulted_as_the_wait_is_left : given.an_abandoned_subscriber_call
{
    Exception? _error;

    async Task Because()
    {
        _error = await Task.Run(TimeOutWaitWhileCallFaults);
        CollectAbandonedCall();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    Exception? TimeOutWaitWhileCallFaults()
    {
        // Keep the source and task off the stack that collects the abandoned call.
        var answer = new TaskCompletionSource<ObserverSubscriberResult>();
        var continuation = new PausedWaitContinuation();
        var previousContext = SynchronizationContext.Current;
        Task<ObserverSubscriberResult> wait;
        try
        {
            SynchronizationContext.SetSynchronizationContext(continuation);
            wait = ObserverSubscriberExtensions.WaitForAnswer(answer.Task, TimeSpan.FromMilliseconds(250), "partition", Stopwatch.GetTimestamp(), CancellationToken.None);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previousContext);
        }

        // Let the timeout win, then fault the underlying call before the wait can process the timeout.
        var resume = continuation.Posted.Task.WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
        answer.SetException(_failure);
        resume();
        return Record.Exception(() => wait.GetAwaiter().GetResult());
    }

    [Fact] void should_not_raise_an_unobserved_task_exception() => Unobserved.ShouldEqual(0);
    [Fact] void should_still_throw_the_timeout_exception() => _error.ShouldBeOfExactType<SubscriberResponseTimedOut>();

    sealed class PausedWaitContinuation : SynchronizationContext
    {
        public TaskCompletionSource<Action> Posted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override void Post(SendOrPostCallback d, object? state) => Posted.SetResult(() => d(state));
    }
}
