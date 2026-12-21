// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing.for_a_client_running_with_a_debugger;

/// <summary>
/// The client reconnects while its handler is paused on a breakpoint, and the recovery step delivers to the new connection.
/// The step waits for the delivery the old connection still runs, then delivers the batch once.
/// </summary>
public class and_the_client_reconnects_while_paused : given.a_job_step_delivering_to_a_debugged_client
{
    readonly TaskCompletionSource _pausedHandlerReturns = new();
    readonly TaskCompletionSource _draining = new(TaskCreationOptions.RunContinuationsAsynchronously);
    DeliveryFence _fence;
    bool _deliveredWhilePaused;
    ObserverSubscriberContext _context;

    void Establish()
    {
        _fence = FencePausedLiveDelivery();
        var reconnected = new ObserverSubscriberTarget(ClientSilo, new ConnectedClient { ConnectionId = "B", IsRunningWithDebugger = true });
        _subscription = _subscription with { Targets = [reconnected] };
        _observer.GetSubscription().Returns(_subscription);
        _jobStep.SetupForTesting(_observer, _client, PausedPartition.ToString(), _subscription);
        _client.Drain().Returns(_ =>
        {
            _draining.TrySetResult();
            return _pausedHandlerReturns.Task;
        });
        _client.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>()).Returns(call =>
        {
            _context = call.Arg<ObserverSubscriberContext>();
            return ObserverSubscriberResult.Ok(first_event_sequence_number);
        });
    }

    async Task Because()
    {
        var perform = _jobStep.InvokePerformStep(_performState);
        await _draining.Task.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
        _deliveredWhilePaused = perform.IsCompleted || _client.ReceivedCalls().Any(call => call.GetMethodInfo().Name == nameof(IObserverSubscriber.OnNext));
        _pausedHandlerReturns.SetResult();
        await perform;
    }

    [Fact] void should_not_deliver_while_the_old_connection_is_paused() => _deliveredWhilePaused.ShouldBeFalse();
    [Fact] void should_deliver_the_batch_once_the_handler_returns() =>
        _ = _client.Received(1).OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>());
    [Fact] void should_deliver_to_the_new_connection() => ((ConnectedClient)_context.Metadata!).ConnectionId.Value.ShouldEqual("B");
    [Fact] void should_release_the_fence() => _ = _observer.Received(1).ReleaseDeliveryFence(_fence.Partition, _fence.ReleaseBy);
}
