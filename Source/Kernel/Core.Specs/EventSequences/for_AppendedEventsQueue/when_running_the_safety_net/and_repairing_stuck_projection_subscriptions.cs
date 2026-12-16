// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Projections;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.EventSequences.for_AppendedEventsQueue.when_running_the_safety_net;

[PerFactSpecificationLifecycle] // Each case drives the queue through a different sequence of passes.
public class and_repairing_stuck_projection_subscriptions : given_stored_observer_progress
{
    static readonly TimeSpan _timeout = TimeSpan.FromSeconds(5);
    readonly IProjectionsManager _manager = Substitute.For<IProjectionsManager>();
    readonly List<Task> _repairs = [];

    [Theory]
    [InlineData(false, ObserverType.Projection, false)]
    [InlineData(true, ObserverType.Projection, true)]
    [InlineData(true, ObserverType.Reactor, false)]
    public async Task should_report_without_requesting_repair_when_disabled_or_ineligible(bool enabled, ObserverType type, bool liveSubscribed)
    {
        await ConfigureRepair(enabled, type);
        if (liveSubscribed)
        {
            await _queue.Subscribe(_observerKey, [_eventType]);
        }

        await RunUntilStuck();

        Warnings.Single()["LiveSubscribed"].ShouldEqual(liveSubscribed);
        _repairs.ShouldBeEmpty();
        await _manager.DidNotReceive().EnsureSubscribedIn(Arg.Any<EventStoreNamespaceName>());
    }

    [Fact]
    async Task should_request_one_repair_and_log_both_observers_without_waiting_or_flowing_request_context()
    {
        const string requestKey = "stuck-projection-repair-caller";
        var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var managerContext = new TaskCompletionSource<object?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondObserver = IdInQueue(0, "another-projection");
        _definitions.Add(new(secondObserver, [_eventType], _eventSequence, ObserverType.Projection, ObserverOwner.Kernel, true));
        StoreState(secondObserver);
        await ConfigureRepair();
        _manager.EnsureSubscribedIn(Namespace).Returns(_ =>
        {
            managerContext.SetResult(RequestContext.Get(requestKey));
            return pending.Task;
        });

        RequestContext.Set(requestKey, "queue caller");
        try
        {
            await RunUntilStuck().WaitAsync(_timeout, TimeProvider.System);
            var inheritedContext = await managerContext.Task.WaitAsync(_timeout, TimeProvider.System);
            inheritedContext.ShouldBeNull();
            pending.Task.IsCompleted.ShouldBeFalse();
        }
        finally
        {
            RequestContext.Remove(requestKey);
            pending.SetResult();
        }

        await _repairs.Single().WaitAsync(_timeout, TimeProvider.System);
        await _manager.Received(1).EnsureSubscribedIn(Namespace);
        var attempt = _logs.StructuredMessages(LogLevel.Information, "RepairingStuckProjectionSubscriptions").Single();
        attempt["Namespace"].ShouldEqual((EventStoreNamespaceName)Namespace);
        var observerIds = (string)attempt["ObserverIds"]!;
        observerIds.Contains(_observerKey.ObserverId.Value, StringComparison.Ordinal).ShouldBeTrue();
        observerIds.Contains(secondObserver.Value, StringComparison.Ordinal).ShouldBeTrue();
    }

    [Fact]
    async Task should_wait_until_the_next_stuck_period_before_retrying_repair()
    {
        await ConfigureRepair();
        await RunUntilStuck();
        await _repairs.Single().WaitAsync(_timeout, TimeProvider.System);

        await RunAfter(TimeSpan.FromSeconds(SafetyNetSeconds));
        _repairs.Count.ShouldEqual(1);

        await RunAfter(_reportAfter);
        await _repairs[1].WaitAsync(_timeout, TimeProvider.System);
        await _manager.Received(2).EnsureSubscribedIn(Namespace);
    }

    [Fact]
    async Task should_log_a_manager_failure_without_failing_the_safety_net_pass()
    {
        var failure = new InvalidOperationException();
        await ConfigureRepair();
        _manager.EnsureSubscribedIn(Namespace).Returns(Task.FromException(failure));

        await RunUntilStuck();
        await _repairs.Single().WaitAsync(_timeout, TimeProvider.System);

        Warnings.Single()["ObserverId"].ShouldEqual(_observerKey.ObserverId);
        _logs.Exceptions.Single().ShouldBeSame(failure);
    }

    [Fact]
    async Task should_forget_the_repair_attempt_when_no_observers_are_reported_stuck_in_the_namespace()
    {
        await ConfigureRepair();
        await RunUntilStuck();
        await _repairs.Single().WaitAsync(_timeout, TimeProvider.System);
        var attemptsField = typeof(AppendedEventsQueue).GetField("_lastProjectionRepairAttempt", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var attempts = (IReadOnlyDictionary<EventStoreNamespaceName, DateTimeOffset>)attemptsField.GetValue(_queue)!;
        attempts.Keys.Single().ShouldEqual((EventStoreNamespaceName)Namespace);

        var id = _observerKey.ObserverId;
        _states[id] = _states[id] with { NextEventSequenceNumber = 7 };
        await RunAfter(_reportAfter);

        attempts.ShouldBeEmpty();
        _repairs.Count.ShouldEqual(1);
    }

    async Task ConfigureRepair(bool enabled = true, ObserverType type = ObserverType.Projection)
    {
        _definitions[0] = _definitions[0] with { Type = type };
        _cursors.Clear();
        _grainFactory.GetGrain<IProjectionsManager>(EventStore).Returns(_manager);
        await SetStuckBehindAfter(_reportAfter, enabled);
        _taskFactory.Run(Arg.Any<Func<Task>>()).Returns(call =>
        {
            var task = Task.Run(call.Arg<Func<Task>>());
            _repairs.Add(task);
            return task;
        });
    }

    async Task RunUntilStuck()
    {
        await RunAfter(TimeSpan.FromSeconds(SafetyNetSeconds));
        await RunAfter(_reportAfter);
    }
}
