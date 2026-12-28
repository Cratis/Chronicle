// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Storage.Observation;
using NSubstitute.Extensions;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_replay_ends_with_unread_events;

public class and_the_original_job_reports_again_after_a_restart : given.an_observer_with_an_unfinished_replay
{
    static readonly EventSequenceNumber _next = 60UL;
    ObserverState _afterReport;

    async Task Establish()
    {
        OnlyUnreadPartition(20UL);
        await EndReplayAndContinue();

        // The whole observer caught up past the end of the replay while the partition was held.
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = _next };
        _eventSequence.Configure().GetTailSequenceNumber().Returns((EventSequenceNumber)59UL);
        await LastContinuedReplayEnds(_replayEnd, handledAllEvents: true);
        await Crash();
        _observer.SetSubscription(subscription);
        await _observer.TransitionTo<Routing>();
        _continued.Clear();
    }

    async Task Because()
    {
        await ReportEndOfReplay();
        _afterReport = await _observer.GetState();
        await RunTimers();
    }

    [Fact] void should_keep_the_cursor_after_the_later_events() => _afterReport.NextEventSequenceNumber.ShouldEqual(_next);
    [Fact] void should_not_hold_the_partition_for_replay_again() => _afterReport.ReplayingPartitions.ShouldBeEmpty();
    [Fact] void should_not_hold_the_partition_for_catch_up() => _afterReport.CatchingUpPartitions.ShouldBeEmpty();
    [Fact] void should_not_replay_the_partition_again() => _continued.ShouldBeEmpty();
}
