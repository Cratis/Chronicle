// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing.for_a_client_running_with_a_debugger;

/// <summary>
/// Stopping the job, as a kernel shutdown does, must not stay stuck behind a handler paused on a breakpoint.
/// </summary>
public class and_the_step_is_cancelled_while_paused : given.a_job_step_delivering_to_a_debugged_client
{
    readonly CancellationTokenSource _cancellation = new();
    readonly TaskCompletionSource _neverReturns = new();
    readonly TaskCompletionSource _draining = new(TaskCreationOptions.RunContinuationsAsynchronously);
    Catch<JobStepResult> _result;

    void Establish()
    {
        FencePausedLiveDelivery();
        _client.Drain().Returns(_ =>
        {
            _draining.TrySetResult();
            return _neverReturns.Task;
        });
    }

    async Task Because()
    {
        var perform = _jobStep.InvokePerformStep(_performState, _cancellation.Token);
        await _draining.Task.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
        await _cancellation.CancelAsync();
        _result = await perform.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
    }

    void Destroy() => _neverReturns.TrySetCanceled();

    [Fact] void should_end_the_step_as_cancelled() => _result.Match(result => result.TryGetError(out var error) && error.Cancelled, _ => false).ShouldBeTrue();
    [Fact] void should_not_deliver_the_batch() =>
        _ = _client.DidNotReceive().OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>());
}
