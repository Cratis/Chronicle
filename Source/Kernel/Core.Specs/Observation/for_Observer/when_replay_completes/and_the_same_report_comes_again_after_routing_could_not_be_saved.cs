// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_replay_completes;

/// <summary>
/// The position was saved, but not that the observer left the replay. The next report must bring it out of the replay.
/// </summary>
public class and_the_same_report_comes_again_after_routing_could_not_be_saved : given.an_observer_ending_a_replay
{
    Exception _firstReport;
    bool _wasOnTheQueue;

    async Task Establish()
    {
        // Routing is stored as the unknown running state.
        _faultable.FailNextWriteOf(ObserverRunningState.Unknown, new InvalidOperationException("storage unavailable"));
        _firstReport = await FailToReportEndOfReplay();
        _wasOnTheQueue = _isOnTheQueue;
    }

    Task Because() => ReportEndOfReplay();

    [Fact] void should_have_failed_the_first_report() => _firstReport.ShouldNotBeNull();
    [Fact] void should_not_have_been_on_the_queue_before_the_report() => _wasOnTheQueue.ShouldBeFalse();
    [Fact] void should_be_on_the_queue() => _isOnTheQueue.ShouldBeTrue();
    [Fact] void should_be_active() => _faultable.Persisted!.RunningState.ShouldEqual(ObserverRunningState.Active);
    [Fact] void should_keep_the_position_the_replay_reached() => _faultable.Persisted!.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)43UL);
    [Fact] void should_not_be_replaying() => _faultable.Persisted!.IsReplaying.ShouldBeFalse();
}
