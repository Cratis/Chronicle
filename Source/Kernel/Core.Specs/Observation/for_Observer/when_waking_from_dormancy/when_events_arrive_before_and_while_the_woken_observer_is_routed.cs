// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

/// <summary>
/// One event reaches the observer between its activation and its routing, and one while routing waits for the tail. Neither passes
/// the events before it: the catch-up that starts at the cursor owns both, and live delivery goes on after it.
/// </summary>
public class when_events_arrive_before_and_while_the_woken_observer_is_routed : given.a_dormant_client_observer
{
    int _deliveredBeforeTheCatchUpFinished;
    Task _arrivedWhileRouting = Task.CompletedTask;

    protected override int ResumeMaxEvents => 1;

    void Establish() => Append(EventAt(0), EventAt(1));

    async Task Because()
    {
        await Wake();
        Append(EventAt(2));
        await RingDoorbell("partition", EventAt(2));

        var arrived = false;
        _eventSequence.GetTailSequenceNumber().Returns(_ =>
        {
            var read = _tail;
            if (!arrived)
            {
                arrived = true;
                Append(EventAt(3));
                _arrivedWhileRouting = RingDoorbell("partition", EventAt(3));
            }

            return read;
        });
        await FinishWake();
        await _arrivedWhileRouting;
        _deliveredBeforeTheCatchUpFinished = _delivered.Count;

        await _observer.RegisterCatchingUpPartitions(["partition"]);
        await _observer.ReportHandledEvents("partition", new Dictionary<EventTypeId, EventCount> { [event_type.Id] = 4 }, JobStepId.New(), 3UL);
        await _observer.CaughtUp(JobId.NotSet, 3UL, 3UL);
        Append(EventAt(4));
        await RingDoorbell("partition", EventAt(4));
    }

    [Fact] void should_not_deliver_past_the_gap() => _deliveredBeforeTheCatchUpFinished.ShouldEqual(0);
    [Fact] void should_ask_for_one_catch_up() => CatchUpsStarted.ShouldEqual(1);
    [Fact] void should_only_deliver_the_event_after_the_catch_up_live() => _delivered.SelectMany(_ => _.Events).Select(_ => _.Context.SequenceNumber.Value).ShouldEqual([4UL]);
    [Fact] void should_move_the_cursor_past_the_last_event() => _stateStorage.State.NextEventSequenceNumber.Value.ShouldEqual(5UL);
}
