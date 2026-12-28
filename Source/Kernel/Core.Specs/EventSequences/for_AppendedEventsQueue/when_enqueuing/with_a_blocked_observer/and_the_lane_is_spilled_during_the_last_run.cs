// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation;

namespace Cratis.Chronicle.EventSequences.for_AppendedEventsQueue.when_enqueuing.with_a_blocked_observer;

public class and_the_lane_is_spilled_during_the_last_run : given.a_blocked_observer_and_a_free_observer
{
    async Task Because()
    {
        try
        {
            await _queue.Enqueue([EventFor("delivering")]);
            await WaitTill(() => !_blockedObserverHandled.IsEmpty);
            await _queue.SpillMatchingToCatchup([EventFor("discarded")]);
        }
        finally
        {
            _release.TrySetResult();
        }

        await _queue.AwaitQueueDepletion();
    }

    [Fact]
    async Task should_only_report_the_event_that_never_reached_the_lane()
    {
        _blockedObserverHandled.Count.ShouldEqual(1);
        await _blockedObserver.Received(1).LiveDeliveriesDiscarded(Arg.Any<IReadOnlyList<DiscardedLiveDelivery>>());
        await _blockedObserver.Received(1).LiveDeliveriesDiscarded(Arg.Is<IReadOnlyList<DiscardedLiveDelivery>>(discarded =>
            discarded.SequenceEqual(new[] { new DiscardedLiveDelivery("discarded", 1UL, 1UL) })));
    }

    void Destroy() => _queue.Dispose();
}
