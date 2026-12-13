// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Threading.Channels;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation;
using Cratis.Metrics;
using Cratis.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.EventSequences.for_AppendedEventsQueue.when_enqueuing.with_live_delivery_admission.given;

public class three_blocked_observers : for_AppendedEventsQueue.given.all_dependencies
{
    protected const int ObserverCount = 3;
    protected static readonly TimeSpan CompletionTimeout = TimeSpan.FromSeconds(10);
    protected readonly Channel<(int Observer, AppendedEvent[] Events)> _delivered = Channel.CreateUnbounded<(int, AppendedEvent[])>();
    protected readonly TaskCompletionSource[] _releases = [.. Enumerable.Range(0, ObserverCount).Select(_ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously))];
    protected AppendedEventsQueue _queue;
    protected AppendedEvent _event;
    protected int _peakDeliveries;
    protected virtual int Limit => 2;
    protected readonly List<IObserver> _observers = [];
    protected readonly List<ObserverKey> _keys = [];
    protected readonly EventType _eventType = new("admission-event", 1);

    readonly Queue<Task<Task>> _unstartedWorkers = new();
    readonly List<Task> _workers = [];
    readonly Lock _deliveryLock = new();
    int _activeDeliveries;

    async Task Establish()
    {
        _taskFactory = Substitute.For<ITaskFactory>();
        _taskFactory.Run(Arg.Any<Func<Task>>()).Returns(call =>
        {
            var worker = new Task<Task>(call.Arg<Func<Task>>());
            _unstartedWorkers.Enqueue(worker);
            var completion = worker.Unwrap();
            _workers.Add(completion);
            return completion;
        });

        _queue = new AppendedEventsQueue(
            _taskFactory,
            _grainFactory,
            Substitute.For<IMeter<AppendedEventsQueue>>(),
            Options.Create(new ChronicleOptions()),
            Substitute.For<ILogger<AppendedEventsQueue>>(),
            liveDeliveryAdmission: CreateAdmission());

        var eventType = _eventType;
        _event = AppendedEvent.Empty() with
        {
            Context = EventContext.Empty with { EventType = eventType, EventSourceId = "partition", SequenceNumber = 1 }
        };

        for (var index = 0; index < ObserverCount; index++)
        {
            var observerIndex = index;
            var key = new ObserverKey($"observer-{observerIndex}", "store", "namespace", "sequence");
            _keys.Add(key);
            var observer = Substitute.For<IObserver>();
            _observers.Add(observer);
            observer.GetSubscription().Returns(ObserverSubscription.Unsubscribed);
            observer.Handle(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>())
                .Returns(call => Handle(observerIndex, call.Arg<IEnumerable<AppendedEvent>>()));
            _grainFactory.GetGrain<IObserver>(key).Returns(observer);
            await _queue.Subscribe(key, [eventType]);
        }
    }

    protected virtual ILiveDeliveryAdmission CreateAdmission() => new LiveDeliveryAdmission(Limit);

    protected void StartWorkers()
    {
        // Start each worker through its first incomplete await. The router runs first and fills all three lanes.
        // When this returns, every lane has tried to dispatch, not just the ones the scheduler happened to run.
        while (_unstartedWorkers.TryDequeue(out var worker))
        {
            worker.RunSynchronously(TaskScheduler.Default);
        }
    }

    async Task Destroy()
    {
        foreach (var release in _releases)
        {
            release.TrySetResult();
        }

        _queue?.Dispose();
        StartWorkers();
        await Task.WhenAll(_workers).WaitAsync(CompletionTimeout, TimeProvider.System);
    }

    async Task Handle(int observer, IEnumerable<AppendedEvent> events)
    {
        lock (_deliveryLock)
        {
            _peakDeliveries = Math.Max(_peakDeliveries, ++_activeDeliveries);
        }

        _delivered.Writer.TryWrite((observer, events.ToArray()));
        await _releases[observer].Task;

        lock (_deliveryLock)
        {
            _activeDeliveries--;
        }
    }
}
