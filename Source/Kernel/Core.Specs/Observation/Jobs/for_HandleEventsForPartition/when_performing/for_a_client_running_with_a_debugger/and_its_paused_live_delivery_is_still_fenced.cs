// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing.for_a_client_running_with_a_debugger;

/// <summary>
/// The catch-up a paused live delivery was handed to must wait for that delivery to return before delivering the batch again,
/// even when no abandoned delivery hold is configured.
/// </summary>
public class and_its_paused_live_delivery_is_still_fenced : given.a_job_step_delivering_to_a_debugged_client
{
    readonly TaskCompletionSource _pausedHandlerReturns = new();
    readonly TaskCompletionSource _draining = new(TaskCreationOptions.RunContinuationsAsynchronously);
    DeliveryFence _fence;
    bool _deliveredWhilePaused;

    void Establish()
    {
        _fence = FencePausedLiveDelivery();
        _client.Drain().Returns(_ =>
        {
            _draining.TrySetResult();
            return _pausedHandlerReturns.Task;
        });
        _client.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>()).Returns(ObserverSubscriberResult.Ok(first_event_sequence_number));
    }

    async Task Because()
    {
        var perform = _jobStep.InvokePerformStep(_performState);
        await _draining.Task.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
        _deliveredWhilePaused = perform.IsCompleted || _client.ReceivedCalls().Any(call => call.GetMethodInfo().Name == nameof(IObserverSubscriber.OnNext));
        _pausedHandlerReturns.SetResult();
        await perform;
    }

    [Fact] void should_not_deliver_while_the_handler_is_paused() => _deliveredWhilePaused.ShouldBeFalse();
    [Fact] void should_deliver_the_batch_once_the_handler_returns() =>
        _ = _client.Received(1).OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>());
    [Fact] void should_release_the_fence() => _ = _observer.Received(1).ReleaseDeliveryFence(_fence.Partition, _fence.ReleaseBy);
}
