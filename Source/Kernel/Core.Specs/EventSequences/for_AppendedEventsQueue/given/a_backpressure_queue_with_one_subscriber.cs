// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Observation;
using Cratis.Metrics;
using Cratis.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.EventSequences.for_AppendedEventsQueue.given;

public abstract class a_backpressure_queue_with_one_subscriber : all_dependencies
{
    protected static readonly TimeSpan _deadline = TimeSpan.FromSeconds(10);
    protected readonly TaskCompletionSource _secondBatchRouted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    protected readonly ConcurrentQueue<string> _spillReasons = [];
    protected AppendedEventsQueue _queue;
    protected IObserver _observer;
    readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly EventType _eventType = new("backpressure-event", 1);
    readonly Meter _meter = new("Core.Specs.AppendedEventsQueue.Backpressure");
    readonly MeterListener _listener = new();
    readonly ConcurrentQueue<Task> _workers = [];
    int _eventsRouted;

    protected virtual bool HoldIngressReader => false;

    protected Task WaitForTeardown() => _release.Task.WaitAsync(TimeSpan.FromMinutes(1), TimeProvider.System);

    protected Task Enqueue(ulong sequenceNumber) => _queue.Enqueue([AppendedEvent.Empty() with
    {
        Context = EventContext.Empty with
        {
            EventType = _eventType,
            EventSourceId = "backpressure-partition",
            SequenceNumber = sequenceNumber
        }
    }]).WaitAsync(_deadline, TimeProvider.System);

    async Task Establish()
    {
        _taskFactory = Substitute.For<ITaskFactory>();
        _taskFactory.Run(Arg.Any<Func<Task>>()).Returns(call => StartWorker(call.Arg<Func<Task>>()));

        var observerKey = new ObserverKey("backpressure-observer", "store", "namespace", "sequence");
        _observer = Substitute.For<IObserver>();
        _observer.CatchUp().Returns(Task.CompletedTask);
        _grainFactory.GetGrain<IObserver>(observerKey).Returns(_observer);

        _listener.InstrumentPublished = (instrument, listener) =>
        {
            if (ReferenceEquals(instrument.Meter, _meter) &&
                (string.Equals(instrument.Name, WellKnownMetricNames.AppendedEventsQueueHandledEvents, StringComparison.Ordinal) ||
                 string.Equals(instrument.Name, WellKnownMetricNames.AppendedEventsQueueObserverSpills, StringComparison.Ordinal)))
            {
                listener.EnableMeasurementEvents(instrument);
            }
        };
        _listener.SetMeasurementEventCallback<int>(RecordMeasurement);
        _listener.Start();

        var meter = Substitute.For<IMeter<AppendedEventsQueue>>();
        meter.ActualMeter.Returns(_meter);
        _queue = new AppendedEventsQueue(
            _taskFactory,
            _grainFactory,
            meter,
            Options.Create(new ChronicleOptions { Events = new Configuration.Events { QueueBoundedCapacity = 1 } }),
            Substitute.For<ILogger<AppendedEventsQueue>>())
        {
            Metrics = meter.BeginScope(new EventSequenceKey(EventSequenceId.Log, "store", "namespace"), 0, MetricNames.Convention)
        };
        await _queue.Subscribe(observerKey, [_eventType]);
    }

    async Task Destroy()
    {
        using var meter = _meter;
        using var listener = _listener;
        _queue?.Dispose();
        _release.TrySetResult();
        await Task.WhenAll(_workers).WaitAsync(_deadline, TimeProvider.System);
    }

    Task StartWorker(Func<Task> work)
    {
        // Construction schedules the ingress reader before any observer lane can exist.
        var hold = HoldIngressReader && _workers.IsEmpty;
        var worker = Task.Factory.StartNew(
            async () =>
            {
                if (hold)
                {
                    await WaitForTeardown();
                }
                await work();
            },
            CancellationToken.None,
            TaskCreationOptions.LongRunning | TaskCreationOptions.DenyChildAttach,
            TaskScheduler.Default).Unwrap();
        _workers.Enqueue(worker);
        return worker;
    }

    void RecordMeasurement(Instrument instrument, int value, ReadOnlySpan<KeyValuePair<string, object?>> tags, object? state)
    {
        if (instrument.Name == WellKnownMetricNames.AppendedEventsQueueHandledEvents)
        {
            // This runs after routing, even if the observer was not spilled.
            if (Interlocked.Add(ref _eventsRouted, value) == 2)
            {
                _secondBatchRouted.TrySetResult();
            }
            return;
        }

        foreach (var tag in tags)
        {
            if (tag.Key == WellKnownTelemetryAttributes.ObserverSpillReason && tag.Value is string reason)
            {
                _spillReasons.Enqueue(reason);
            }
        }
    }
}
