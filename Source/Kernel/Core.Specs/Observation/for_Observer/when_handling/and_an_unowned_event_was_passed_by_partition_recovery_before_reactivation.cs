// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

/// <summary>
/// A queued live event of another partition that a partition job's completion passed must become catch-up work even after the observer reactivates.
/// </summary>
public class and_an_unowned_event_was_passed_by_partition_recovery_before_reactivation : given.an_observer_with_skip_detection
{
    EventSequenceNumber _cursorAfterReactivation;

    async Task Establish()
    {
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 102UL };
        await _observer.PartitionFailed("P", 100UL, ["Failed handler"], string.Empty);
        await _observer.FailedPartitionRecovered("P", 103UL);
        _eventSequence.GetTailSequenceNumber().Returns((EventSequenceNumber)103UL);
        await Crash();
        _observer.SetSubscription(subscription);
        await _observer.TransitionTo<Routing>();
        _jobsManager.ClearReceivedCalls();
        _cursorAfterReactivation = _stateStorage.State.NextEventSequenceNumber;
    }

    async Task Because() =>
        await _observer.Handle("Q", [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 102UL)]);

    [Fact] void should_have_kept_the_cursor_past_the_queued_event_across_reactivation() => _cursorAfterReactivation.ShouldEqual((EventSequenceNumber)104UL);
    [Fact]
    void should_start_one_catch_up_from_the_missed_event() => _jobsManager.Received(1)
        .Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Is<CatchUpObserverPartitionRequest>(request => request.Key == (Key)"Q" && request.FromSequenceNumber == (EventSequenceNumber)102UL));
    [Fact] void should_keep_the_missed_delivery_pending() => _stateStorage.State.CatchingUpPartitions.ShouldContain((Key)"Q");
}
