// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation;

namespace Cratis.Chronicle.EventSequences.for_AppendedEventsQueue.when_enqueuing.with_observer_that_is_unreachable;

public class and_the_discard_notice_fails_once : given.an_unreachable_observer
{
    readonly TaskCompletionSource<IReadOnlyList<DiscardedLiveDelivery>> _received = new(TaskCreationOptions.RunContinuationsAsynchronously);
    IReadOnlyList<DiscardedLiveDelivery> _discarded;
    int _attempts;

    void Establish() => _observer.LiveDeliveriesDiscarded(Arg.Any<IReadOnlyList<DiscardedLiveDelivery>>()).Returns(call =>
    {
        if (Interlocked.Increment(ref _attempts) == 1)
        {
            return Task.FromException(new TimeoutException("the observer did not answer"));
        }

        _received.TrySetResult(call.Arg<IReadOnlyList<DiscardedLiveDelivery>>());
        return Task.CompletedTask;
    });

    async Task Because()
    {
        await _queue.SpillMatchingToCatchup([_firstEvent]);
        await _clock.AdvanceNextDelay();
        _discarded = await _received.Task.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
    }

    [Fact] void should_tell_the_observer_which_event_was_discarded() => _discarded.Single().First.ShouldEqual(_firstEvent.Context.SequenceNumber);
}
