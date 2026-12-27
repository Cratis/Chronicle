// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;
using NSubstitute.Extensions;

namespace Cratis.Chronicle.Observation.for_Observer.when_replay_completes;

/// <summary>
/// Routing after the replay failed, and the watchdog has routed the observer since. The next report must leave the working
/// queue subscription alone.
/// </summary>
public class and_the_same_report_comes_again_after_the_watchdog_routed : when_watchdog_runs.given.an_observer_with_client_owned_subscription
{
    static readonly JobId _replayJob = JobId.New();
    Exception _firstReport;
    bool _lookupFails;
    int _subscriptions;
    int _subscriptionsByWatchdog;

    async Task Establish()
    {
        _connectedClientsGrain.IsConnected(_connectedClient.ConnectionId).Returns(Task.FromResult(true));
        _jobsManager.Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(_replayJob)));
        _eventSequence.Configure().GetTailSequenceNumber()
            .Returns(_ => _lookupFails ? throw new InvalidOperationException("sequence unavailable") : (EventSequenceNumber)42UL);
        _appendedEventsQueues.Configure().Subscribe(Arg.Any<ObserverKey>(), Arg.Any<EventTypeSet>(), Arg.Any<ObserverFilters?>())
            .Returns(call =>
            {
                _subscriptions++;
                return new AppendedEventsQueueSubscription(call.Arg<ObserverKey>(), 0);
            });
        await _observer.Replay();

        _lookupFails = true;
        _firstReport = await Cratis.Specifications.Catch.Exception(() => _observer.Replayed(42UL, null, _replayJob));
        _lookupFails = false;

        _subscriptions = 0;
        await _observer.RunWatchdogAsync();
        _subscriptionsByWatchdog = _subscriptions;
        _appendedEventsQueues.ClearReceivedCalls();
    }

    async Task Because() => await _observer.Replayed(42UL, null, _replayJob);

    [Fact] void should_have_failed_the_first_report() => _firstReport.ShouldNotBeNull();
    [Fact] void should_have_been_subscribed_to_the_queue_by_the_watchdog() => _subscriptionsByWatchdog.ShouldEqual(1);
    [Fact] void should_not_leave_the_queue() => _appendedEventsQueues.DidNotReceive().Unsubscribe(Arg.Any<AppendedEventsQueueSubscription>());
    [Fact] void should_not_subscribe_to_the_queue_again() => _subscriptions.ShouldEqual(_subscriptionsByWatchdog);
    [Fact] void should_be_active() => _stateStorage.State.RunningState.ShouldEqual(ObserverRunningState.Active);
    [Fact] void should_keep_the_position_the_replay_reached() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)43UL);
}
