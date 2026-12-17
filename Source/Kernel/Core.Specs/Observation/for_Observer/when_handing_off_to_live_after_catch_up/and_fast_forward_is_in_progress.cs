// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_handing_off_to_live_after_catch_up;

public class and_fast_forward_is_in_progress : given.an_observer_concluding_catch_up_behind_the_tail
{
    readonly TaskCompletionSource<EventSequenceNumber> _tail = new(TaskCreationOptions.RunContinuationsAsynchronously);
    EventSequenceNumber _next;

    void Establish()
    {
        _log.Add(EventAt(11));
        _eventSequence.GetTailSequenceNumber().Returns(_ => _tail.Task);
    }

    async Task Because()
    {
        var fastForward = _observer.FastForward();
        await Conclude().WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
        _tail.SetResult(11UL);
        await fastForward.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
        await _silo.TimerRegistry.FireAllAsync();
        _next = (await _observer.GetState()).NextEventSequenceNumber;
    }

    [Fact] void should_not_backfill_the_skipped_range() => _delivered.ShouldBeEmpty();
    [Fact] void should_advance_to_the_end_of_the_skipped_range() => _next.Value.ShouldEqual(12UL);
}
