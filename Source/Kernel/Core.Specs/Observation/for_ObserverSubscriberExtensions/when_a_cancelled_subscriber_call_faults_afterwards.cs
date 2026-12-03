// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace Cratis.Chronicle.Observation.for_ObserverSubscriberExtensions;

public class when_a_cancelled_subscriber_call_faults_afterwards : given.an_abandoned_subscriber_call
{
    async Task Because()
    {
        await Task.Run(CancelWaitThenFaultCall);
        CollectAbandonedCall();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    void CancelWaitThenFaultCall()
    {
        // Keep the source and task off the stack that collects the abandoned call.
        using var cancellation = new CancellationTokenSource();
        var answer = new TaskCompletionSource<ObserverSubscriberResult>();
        var wait = ObserverSubscriberExtensions.WaitForAnswer(answer.Task, TimeSpan.Zero, "partition", Stopwatch.GetTimestamp(), cancellation.Token);
        cancellation.Cancel();
        Assert.ThrowsAny<OperationCanceledException>(() => wait.WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult());
        answer.SetException(_failure);
    }

    [Fact] void should_not_raise_an_unobserved_task_exception() => Unobserved.ShouldEqual(0);
}
