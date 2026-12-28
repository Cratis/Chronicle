// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_replay_completes;

/// <summary>
/// The observer had subscribed to the queue, but could not tell whether it missed events. The next report must find that out.
/// </summary>
public class and_the_same_report_comes_again_after_the_tail_could_not_be_read_on_the_queue : given.an_observer_ending_a_replay
{
    Exception _firstReport;

    async Task Establish()
    {
        _tailCannotBeRead = () => _subscriptions > 0;
        _firstReport = await FailToReportEndOfReplay();
        _tailCannotBeRead = () => false;
    }

    Task Because() => ReportEndOfReplay();

    [Fact] void should_have_failed_the_first_report() => _firstReport.ShouldNotBeNull();
    [Fact] void should_be_on_the_queue() => _isOnTheQueue.ShouldBeTrue();
    [Fact] void should_be_active() => _faultable.Persisted!.RunningState.ShouldEqual(ObserverRunningState.Active);
    [Fact] void should_keep_the_position_the_replay_reached() => _faultable.Persisted!.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)43UL);
}
