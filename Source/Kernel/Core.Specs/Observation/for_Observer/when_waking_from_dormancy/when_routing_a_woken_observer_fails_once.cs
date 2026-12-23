// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

/// <summary>
/// The scheduled turn fails, the watchdog routes the observer instead, and the catch-up it starts makes progress. The observer
/// allows a single recovery, so a later strand would quarantine it if the failed turn still counted.
/// </summary>
public class when_routing_a_woken_observer_fails_once : given.a_dormant_client_observer
{
    int _catchUpsAfterTheFailure;
    int _catchUpsAfterTheWatchdog;

    protected override int ResumeMaxEvents => 1;

    void Establish() => Append(EventAt(0), EventAt(1));

    protected override Observers CreateObserversConfig() => new()
    {
        WriteCoalescingInterval = 0,
        IdleDeactivationAfter = 0,
        DormantAfter = DormantAfter,
        DormantResumeMaxEvents = ResumeMaxEvents,
        DurableSubscriptions = Mode,
        MaxCatchupRecoveryAttempts = 1
    };

    async Task Because()
    {
        await Wake();
        _eventSequence.GetTailSequenceNumber().Returns(Task.FromException<EventSequenceNumber>(new TimeoutException("The event sequence did not answer")));
        await FinishWake();
        _catchUpsAfterTheFailure = CatchUpsStarted;

        _eventSequence.GetTailSequenceNumber().Returns(_ => _tail);
        await RunWatchdogAfter(TimeSpan.Zero);
        _catchUpsAfterTheWatchdog = CatchUpsStarted;

        await _observer.RegisterCatchingUpPartitions(["partition"]);
        await _observer.CaughtUp(JobId.NotSet, 1UL, 1UL);
        await _observer.CatchUp();
        await RunWatchdogAfter(TimeSpan.Zero);
    }

    [Fact] void should_not_have_started_a_catch_up_in_the_failed_turn() => _catchUpsAfterTheFailure.ShouldEqual(0);
    [Fact] void should_catch_up_when_the_watchdog_routes_it() => _catchUpsAfterTheWatchdog.ShouldEqual(1);
    [Fact] void should_not_count_the_failed_turn_against_a_later_recovery() => _stateStorage.State.RunningState.ShouldNotEqual(ObserverRunningState.Quarantined);
}
