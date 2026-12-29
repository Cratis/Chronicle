// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.States;

namespace Cratis.Chronicle.Observation.for_Observer.when_replay_completes;

/// <summary>
/// The observer was quarantined after the replay ended. The next report must not bring it out of the quarantine.
/// </summary>
public class and_the_same_report_comes_again_after_the_observer_was_quarantined : given.an_observer_ending_a_replay
{
    async Task Establish()
    {
        await ReportEndOfReplay();
        await _observer.TransitionTo<QuarantinedObserver>();
    }

    Task Because() => ReportEndOfReplay();

    [Fact] async Task should_stay_quarantined() => (await _observer.GetCurrentState()).ShouldBeOfExactType<QuarantinedObserver>();
    [Fact] void should_not_subscribe_to_the_queue_again() => _subscriptions.ShouldEqual(1);
}
