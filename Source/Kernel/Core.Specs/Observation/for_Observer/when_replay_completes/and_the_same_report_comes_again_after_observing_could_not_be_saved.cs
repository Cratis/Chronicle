// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_replay_completes;

/// <summary>
/// The observer observes and has missed nothing, but that was not saved. The next report must save it, or the observer cannot
/// resume its durable subscription later, and leave its queue subscription alone.
/// </summary>
public class and_the_same_report_comes_again_after_observing_could_not_be_saved : given.an_observer_ending_a_replay
{
    Exception _firstReport;
    ObserverRunningState _savedByFirstReport;

    async Task Establish()
    {
        _faultable.FailNextWriteOf(ObserverRunningState.Active, new InvalidOperationException("storage unavailable"));
        _firstReport = await FailToReportEndOfReplay();
        _savedByFirstReport = _faultable.Persisted!.RunningState;
    }

    Task Because() => ReportEndOfReplay();

    [Fact] void should_have_failed_the_first_report() => _firstReport.ShouldNotBeNull();
    [Fact] void should_not_have_saved_that_it_observes_the_first_time() => _savedByFirstReport.ShouldNotEqual(ObserverRunningState.Active);
    [Fact] void should_save_that_it_observes() => _faultable.Persisted!.RunningState.ShouldEqual(ObserverRunningState.Active);
    [Fact] void should_be_on_the_queue() => _isOnTheQueue.ShouldBeTrue();
    [Fact] void should_not_subscribe_to_the_queue_again() => _subscriptions.ShouldEqual(1);
    [Fact] void should_keep_the_position_the_replay_reached() => _faultable.Persisted!.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)43UL);
}
