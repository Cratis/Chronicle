// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer;

/// <summary>
/// A catch-up can conclude while a live delivery suspends observer state writes.
/// </summary>
[PerFactSpecificationLifecycle]
public class when_a_queued_replay_handover_write_is_suspended : given.an_observer_with_its_jobs
{
    /// <summary>
    /// Routes the observer at the end of catch-up without submitting the replay before its handover can be saved.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    [Fact]
    public async Task should_finish_catch_up_and_let_the_watchdog_start_the_queued_replay()
    {
        EventSequenceNumber through = 9UL;
        EventSequenceNumber live = 10UL;
        var catchUpJob = JobId.New();
        var timeout = TimeSpan.FromSeconds(5);
        var delivering = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var deliveryResult = new TaskCompletionSource<ObserverSubscriberResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        _definitionStorage.State = _definitionStorage.State with { Type = ObserverType.Reactor, EventTypes = [EventType.Unknown] };
        AllowReplay();
        _events.Append(through.Value, partition.Value.ToString()!);
        ObserverHasMovedTo(live.Value);
        await _observer.RegisterCatchingUpPartitions(catchUpJob, null, [partition]);
        await _observer.ReplayPartitionTo(partition, through);
        _subscriber.OnNext(other_partition, Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(_ =>
            {
                delivering.TrySetResult();
                return deliveryResult.Task;
            });

        var delivery = _observer.Handle(other_partition, [_events.Append(live.Value, other_partition.Value.ToString()!)]);
        try
        {
            await delivering.Task.WaitAsync(timeout, TimeProvider.System);
            await _observer.CaughtUp(catchUpJob, through, live).WaitAsync(timeout, TimeProvider.System);

            (await _observer.GetState()).TailEventSequenceNumber.ShouldEqual(live);
            StartedRequests<ReplayObserverPartitionRequest>().ShouldBeEmpty();
        }
        finally
        {
            deliveryResult.TrySetResult(ObserverSubscriberResult.Ok(live));
            await delivery.WaitAsync(timeout, TimeProvider.System);
        }

        StartedRequests<ReplayObserverPartitionRequest>().ShouldBeEmpty();
        await _observer.RunWatchdogAsync();
        StartedRequests<ReplayObserverPartitionRequest>().Single().Key.ShouldEqual(partition);
    }
}
