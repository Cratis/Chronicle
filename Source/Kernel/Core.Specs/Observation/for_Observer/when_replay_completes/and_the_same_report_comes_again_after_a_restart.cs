// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_replay_completes;

/// <summary>
/// The replay ended durably, but routing was not saved. The repeat must bring the observer onto the queue without replaying again.
/// </summary>
public class and_the_same_report_comes_again_after_a_restart : given.an_observer_ending_a_replay
{
    Exception? _firstReport;
    bool _wasOnTheQueue;

    async Task Establish()
    {
        // Routing is stored as the unknown running state.
        _faultable.FailNextWriteOf(ObserverRunningState.Unknown, new InvalidOperationException("storage unavailable"));
        _firstReport = await FailToReportEndOfReplay();
        _jobsManager.ClearReceivedCalls();
        await Crash();
        _observer.SetSubscription(subscription);
        _wasOnTheQueue = _isOnTheQueue;
    }

    Task Because() => ReportEndOfReplay();

    [Fact] void should_have_failed_the_first_report() => _firstReport.ShouldNotBeNull();
    [Fact] void should_not_have_been_on_the_queue_before_the_report() => _wasOnTheQueue.ShouldBeFalse();
    [Fact] void should_not_start_another_replay() => _jobsManager.DidNotReceive().Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>());
    [Fact] void should_be_on_the_queue() => _isOnTheQueue.ShouldBeTrue();
    [Fact] void should_be_active() => _stateStorage.State.RunningState.ShouldEqual(ObserverRunningState.Active);
    [Fact] void should_not_be_replaying() => _stateStorage.State.IsReplaying.ShouldBeFalse();
    [Fact] void should_keep_the_position_the_replay_reached() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)43UL);
}
