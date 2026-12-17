// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_handing_off_to_live_after_catch_up;

public class and_a_live_call_claims_the_handoff_before_the_timer : given.an_observer_concluding_catch_up_behind_the_tail
{
    void Establish() => _log.Add(EventAt(11));

    async Task Because()
    {
        await Conclude();
        await _observer.Handle("p", [EventAt(11), EventAt(12)]).WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_backfill_before_the_live_event_and_drop_the_overlap() => _delivered.Select(_ => _.Context.SequenceNumber.Value).ShouldEqual([11UL, 12UL]);
    [Fact] async Task should_not_backfill_again_on_the_timer() => await _eventSequenceStorage.Received(1).GetRange(
        Arg.Any<EventSequenceNumber>(), Arg.Any<EventSequenceNumber>(), null, Arg.Any<IEnumerable<EventType>>(), null, Arg.Any<CancellationToken>());
}
