// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.Metrics;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Metrics;
using Microsoft.Extensions.Logging;
using NSubstitute.ExceptionExtensions;

namespace Cratis.Chronicle.EventSequences.for_AppendedEventsQueue.when_running_the_safety_net;

[PerFactSpecificationLifecycle] // Each case drives the queue through a different sequence of passes.
public class and_observers_may_be_stuck_behind : given_stored_observer_progress
{
    readonly Meter _meter = new("Cratis.Chronicle.Core.Specs.StuckBehind");

    internal override AppendedEventsQueueMetrics? CreateMetrics()
    {
        var meter = Substitute.For<IMeter<AppendedEventsQueue>>();
        meter.ActualMeter.Returns(_meter);
        return meter.BeginScope(new(_eventSequence, EventStore, Namespace), 0, MetricNames.Convention);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_report_an_unchanged_observer_at_most_once_in_each_stuck_period(bool liveSubscribed)
    {
        var measurements = new List<int>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, enabledBy) =>
        {
            if (instrument.Meter == _meter && instrument.Name == WellKnownMetricNames.ObserverStuckBehind)
            {
                enabledBy.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<int>((_, count, tags, _) =>
        {
            foreach (var tag in tags)
            {
                if (tag.Key == WellKnownTelemetryAttributes.ObserverId && Equals(tag.Value, _observerKey.ObserverId))
                {
                    measurements.Add(count);
                }
            }
        });
        listener.Start();
        if (liveSubscribed)
        {
            await _queue.Subscribe(_observerKey, [_eventType]);
        }

        var pass = TimeSpan.FromSeconds(SafetyNetSeconds);
        await RunAfter(pass);
        await RunAfter(pass);
        Warnings.ShouldBeEmpty();

        _eventSequenceGrain.ClearReceivedCalls();
        await RunAfter(pass);
        await _eventSequenceGrain.Received(1).GetTailSequenceNumberForEventTypes(Arg.Is<IEnumerable<EventType>>(types => types.Single().Id == _eventType.Id));
        await RunAfter(pass);

        var warning = Warnings.Single();
        warning["ObserverId"].ShouldEqual(_observerKey.ObserverId);
        warning["LiveSubscribed"].ShouldEqual(liveSubscribed);
        measurements.Single().ShouldEqual(1);
        await _observerStates.Received(2).GetAll();

        await RunAfter(pass);
        Warnings.Count().ShouldEqual(2);
        measurements.ShouldEqual([1, 1]);
    }

    [Fact]
    async Task should_report_a_disconnected_projection_without_a_durable_subscription_without_waking_it()
    {
        var id = _observerKey.ObserverId;
        _cursors.Clear();
        _definitions.Clear();
        _definitions.Add(new(id, [_eventType], _eventSequence, ObserverType.Projection, ObserverOwner.Kernel, true));
        _states[id] = _states[id] with { RunningState = ObserverRunningState.Disconnected, DurableSubscription = null };
        await _queue.ReadInstances();

        await RunAfter(TimeSpan.FromSeconds(SafetyNetSeconds));
        await RunAfter(_reportAfter);

        var warning = Warnings.Single();
        warning["ObserverId"].ShouldEqual(id);
        warning["HasDurableSubscription"].ShouldEqual(false);
        await _observer.DidNotReceive().RunWatchdogOnce();
    }

    [Fact]
    async Task should_not_report_a_live_observer_whose_stored_cursor_progresses()
    {
        await _queue.Subscribe(_observerKey, [_eventType]);
        await RunAfter(TimeSpan.FromSeconds(SafetyNetSeconds));
        _states[_observerKey.ObserverId] = _states[_observerKey.ObserverId] with { NextEventSequenceNumber = 6 };
        await RunAfter(_reportAfter);

        Warnings.ShouldBeEmpty();
    }

    [Fact]
    async Task should_not_report_an_idle_observer_with_only_unrelated_events_waiting()
    {
        await _queue.Subscribe(_observerKey, [_eventType]);
        _tails.Clear();
        _tails["unrelated-type"] = 7;
        _eventSequenceGrain.GetTailSequenceNumber().Returns((EventSequenceNumber)7);
        var pass = TimeSpan.FromSeconds(SafetyNetSeconds);
        await RunAfter(pass);
        await RunAfter(_reportAfter);
        await RunAfter(pass);
        await _eventSequenceGrain.Received(1).GetTailSequenceNumberForEventTypes(Arg.Is<IEnumerable<EventType>>(types => types.Single().Id == _eventType.Id));
        await RunAfter(pass);

        await _eventSequenceGrain.Received(2).GetTailSequenceNumberForEventTypes(Arg.Is<IEnumerable<EventType>>(types => types.Single().Id == _eventType.Id));
        Warnings.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(ObserverRunningState.Quarantined, AlertDisposition.Active, 0, false)]
    [InlineData(ObserverRunningState.Active, AlertDisposition.Retired, 0, false)]
    [InlineData(ObserverRunningState.Replaying, AlertDisposition.Active, 0, false)]
    [InlineData(ObserverRunningState.Active, AlertDisposition.Active, 0, true)]
    [InlineData(ObserverRunningState.Active, AlertDisposition.Active, 1, false)]
    public async Task should_exclude_observers_with_an_existing_explanation_for_no_progress(
        ObserverRunningState runningState, AlertDisposition disposition, int failedPartitions, bool isReplaying)
    {
        var id = _observerKey.ObserverId;
        _states[id] = _states[id] with
        {
            RunningState = runningState,
            AlertDisposition = disposition,
            FailedPartitionCount = failedPartitions,
            IsReplaying = isReplaying
        };
        await RunAfter(TimeSpan.FromSeconds(SafetyNetSeconds));
        await RunAfter(_reportAfter);

        Warnings.ShouldBeEmpty();
    }

    [Fact]
    async Task should_limit_warnings_and_report_with_unknown_jobs_when_the_job_store_fails()
    {
        var jobs = _storage.GetEventStore(EventStore).GetNamespace(Namespace).Jobs;
        jobs.GetJobs(Arg.Any<JobQuery>()).ThrowsAsync(new InvalidOperationException());
        foreach (var index in Enumerable.Range(1, 21))
        {
            var id = IdInQueue(0, $"stuck-{index}");
            Route(id);
            StoreState(id);
        }

        await RunAfter(TimeSpan.FromSeconds(SafetyNetSeconds));
        await RunAfter(_reportAfter);

        Warnings.Count().ShouldEqual(20);
        Warnings.All(warning => Equals(warning["Jobs"], "unknown")).ShouldBeTrue();
        await jobs.Received(1).GetJobs(Arg.Any<JobQuery>());
        _logs.StructuredMessages(LogLevel.Warning, "StuckObserverReportsSuppressed").Single()["Count"].ShouldEqual(2);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task should_not_read_progress_or_report_when_reporting_is_disabled(int thresholdSeconds)
    {
        await SetStuckBehindAfter(TimeSpan.FromSeconds(thresholdSeconds));
        await RunAfter(TimeSpan.FromSeconds(SafetyNetSeconds));
        await RunAfter(_reportAfter);

        await _observerStates.DidNotReceive().GetAll();
        Warnings.ShouldBeEmpty();
        (await WasRung()).ShouldBeTrue();
    }

    void Destroy() => _meter.Dispose();

    [Fact]
    async Task should_still_wake_an_eligible_observer_when_scanning_stored_progress_fails()
    {
        _observerStates.GetAll().Returns(Task.FromException<IEnumerable<ObserverState>>(new InvalidOperationException()));
        await RunAfter(TimeSpan.FromSeconds(SafetyNetSeconds));

        Warnings.ShouldBeEmpty();
        (await WasRung()).ShouldBeTrue();
    }
}
