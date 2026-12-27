// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_replay_completes;

/// <summary>
/// The missed event is still waiting, and the queue does not deliver it. The next report must route the observer.
/// </summary>
public class and_the_same_report_comes_again_while_on_the_queue_and_the_missed_event_is_still_there : given.an_observer_on_the_queue_that_missed_an_event_during_replay
{
    void Establish() => _lookupsThatFindTheEvent = 1;

    async Task Because() => await _observer.Replayed(42UL, null, _replayJob);

    [Fact] void should_have_failed_the_first_report() => _firstReport.ShouldNotBeNull();
    [Fact] void should_have_been_on_the_queue_once_during_the_first_report() => _subscriptionsByFirstReport.ShouldEqual(1);
    [Fact] void should_route_and_subscribe_to_the_queue_again() => _subscriptions.ShouldEqual(2);
    [Fact] void should_be_active() => _faultable.Persisted!.RunningState.ShouldEqual(ObserverRunningState.Active);
    [Fact] void should_continue_after_the_event() => _faultable.Persisted!.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)44UL);
}
