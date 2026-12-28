// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Metrics;
using Cratis.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

public class and_a_live_lane_spills_between_partition_runs : given.an_observer_with_skip_detection
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_repair_only_the_undispatched_suffix_even_if_the_subscription_is_replaced(bool replaceSubscription)
    {
        var firstRun = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finishFirstRun = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var overflowReported = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var notices = new ConcurrentQueue<DiscardedLiveDelivery>();
        var live = new ConcurrentQueue<ulong>();
        var observer = Substitute.For<IObserver>();
        observer.GetSubscription().Returns(subscription);
        observer.Handle(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>()).Returns(async call =>
        {
            foreach (var @event in call.Arg<IEnumerable<AppendedEvent>>()) live.Enqueue(@event.Context.SequenceNumber.Value);
            if (firstRun.TrySetResult()) await finishFirstRun.Task;
        });
        observer.LiveDeliveriesDiscarded(Arg.Any<IReadOnlyList<DiscardedLiveDelivery>>()).Returns(call =>
        {
            foreach (var range in call.Arg<IReadOnlyList<DiscardedLiveDelivery>>())
            {
                notices.Enqueue(range);
                if (range.Partition == (Key)"overflow") overflowReported.TrySetResult();
            }
            return Task.CompletedTask;
        });
        var grains = Substitute.For<IGrainFactory>();
        grains.GetGrain<IObserver>(_observerKey).Returns(observer);
        var tasks = Substitute.For<ITaskFactory>();
        tasks.Run(Arg.Any<Func<Task>>()).Returns(call => Task.Run(call.Arg<Func<Task>>()));
        using var queue = new AppendedEventsQueue(
            tasks,
            grains,
            Substitute.For<IMeter<AppendedEventsQueue>>(),
            Options.Create(new ChronicleOptions { Events = new() { QueueBoundedEvents = 3 } }),
            Substitute.For<ILogger<AppendedEventsQueue>>());
        await queue.Subscribe(_observerKey, [event_type]);

        try
        {
            await queue.Enqueue([EventAt(10, "A"), EventAt(11, "B"), EventAt(12, "A")]);
            await firstRun.Task.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
            await queue.Enqueue([EventAt(13, "overflow")]);
            await overflowReported.Task.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
            if (replaceSubscription)
            {
                await queue.Subscribe(_observerKey, [event_type]);
                await queue.Enqueue([EventAt(14, "replacement")]);
            }
        }
        finally
        {
            finishFirstRun.TrySetResult();
        }

        await queue.AwaitQueueDepletion();

        live.ToArray().ShouldEqual(replaceSubscription ? new[] { 10UL, 14UL } : new[] { 10UL });
        await observer.Received(2).LiveDeliveriesDiscarded(Arg.Any<IReadOnlyList<DiscardedLiveDelivery>>());
        notices.ToArray().ShouldEqual(new DiscardedLiveDelivery[] { new("overflow", 13UL, 13UL), new("B", 11UL, 11UL), new("A", 12UL, 12UL) });

        // An unrelated partition job has moved the observer's cursor past the suffix by the time it processes the notices.
        PersistStartedPartitionCatchUps();
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 11UL };
        await _observer.PartitionFailed("other partition", 9UL, ["Failed handler"], string.Empty);
        await _observer.FailedPartitionRecovered("other partition", 12UL);
        _jobsManager.ClearReceivedCalls();
        await _observer.LiveDeliveriesDiscarded(notices.ToArray());

        await _jobsManager.Received(2).Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Any<CatchUpObserverPartitionRequest>());
        await _jobsManager.Received(1).Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Is<CatchUpObserverPartitionRequest>(request =>
            request.Key == (Key)"B" && request.FromSequenceNumber == (EventSequenceNumber)11UL));
        await _jobsManager.Received(1).Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Is<CatchUpObserverPartitionRequest>(request =>
            request.Key == (Key)"A" && request.FromSequenceNumber == (EventSequenceNumber)12UL));
    }

    static AppendedEvent EventAt(ulong sequence, string partition)
    {
        var @event = AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, sequence);
        return @event with { Context = @event.Context with { EventSourceId = partition } };
    }
}
