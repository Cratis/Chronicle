// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;
using Cratis.Metrics;
using Cratis.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Observation.for_Observer.when_deactivating_a_resident_observer;

/// <summary>
/// Leaving live delivery must not lose a queued event that another partition's job passed.
/// </summary>
public class and_a_partition_job_passed_a_queued_event : given.an_observer_with_skip_detection
{
    static readonly TimeSpan _deadline = TimeSpan.FromSeconds(5);
    readonly TaskCompletionSource<Task> _laneScheduled = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _runLane = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly List<Task> _notices = [];
    AppendedEventsQueue _queue;
    int _workers;

    async Task Establish()
    {
        var tasks = Substitute.For<ITaskFactory>();
        tasks.Run(Arg.Any<Func<Task>>()).Returns(call =>
        {
            var work = call.Arg<Func<Task>>();
            if (Interlocked.Increment(ref _workers) == 1) return Task.Run(work);

            var lane = RunLane(work);
            _laneScheduled.SetResult(lane);
            return lane;
        });
        var observerReference = Substitute.For<IObserver>();
        observerReference.LiveDeliveriesDiscarded(Arg.Any<IReadOnlyList<DiscardedLiveDelivery>>())
            .Returns(call =>
            {
                var notice = _observer.LiveDeliveriesDiscarded(call.Arg<IReadOnlyList<DiscardedLiveDelivery>>());
                _notices.Add(notice);
                return notice;
            });
        var grainFactory = Substitute.For<IGrainFactory>();
        grainFactory.GetGrain<IObserver>(_observerKey).Returns(observerReference);
        _queue = new(tasks, grainFactory, Substitute.For<IMeter<AppendedEventsQueue>>(), Options.Create(new Configuration.ChronicleOptions()), NullLogger<AppendedEventsQueue>.Instance, clusterReleases: _clusterReleases);
        _appendedEventsQueues.Unsubscribe(Arg.Any<AppendedEventsQueueSubscription>())
            .Returns(call => _queue.Unsubscribe(call.Arg<AppendedEventsQueueSubscription>().ObserverKey));
        await _queue.Subscribe(_observerKey, [event_type]);

        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 102UL };
        await _observer.PartitionFailed("P", 100UL, ["Failed handler"], string.Empty);
        await _queue.Enqueue([QueuedEvent("Q", 102UL), QueuedEvent("P", 103UL)]);
        await _laneScheduled.Task.WaitAsync(_deadline, TimeProvider.System);
        await _observer.FailedPartitionRecovered("P", 103UL);
        _eventSequence.GetTailSequenceNumber().Returns((EventSequenceNumber)103UL);
        _jobsManager.ClearReceivedCalls();
    }

    async Task Because()
    {
        await Reactivate();
        _observer.SetSubscription(subscription);
        await _observer.TransitionTo<Routing>();

        // Release the retired lane after the new activation can receive any notice it sends.
        _runLane.SetResult();
        await (await _laneScheduled.Task).WaitAsync(_deadline, TimeProvider.System);
        await Task.WhenAll(_notices).WaitAsync(_deadline, TimeProvider.System);
    }

    void Destroy()
    {
        _runLane.TrySetResult();
        _queue.Dispose();
    }

    [Fact] async Task should_leave_the_old_subscription() => (await _queue.GetSubscriptions()).ShouldBeEmpty();
    [Fact] void should_keep_the_cursor_past_the_queued_event() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)104UL);
    [Fact] void should_start_one_catch_up_for_the_dropped_event() => _jobsManager.Received(1)
        .Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Is<CatchUpObserverPartitionRequest>(request => request.Key == (Key)"Q" && request.FromSequenceNumber == (EventSequenceNumber)102UL));
    [Fact] void should_not_start_a_catch_up_for_the_recovered_partition() => _jobsManager.DidNotReceive()
        .Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Is<CatchUpObserverPartitionRequest>(request => request.Key == (Key)"P"));

    static AppendedEvent QueuedEvent(EventSourceId partition, EventSequenceNumber sequenceNumber) => AppendedEvent.Empty() with
    {
        Context = EventContext.Empty with { EventType = event_type, EventSourceId = partition, SequenceNumber = sequenceNumber }
    };

    async Task RunLane(Func<Task> work)
    {
        await _runLane.Task;
        await work();
    }
}
