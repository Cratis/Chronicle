// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences.for_AppendedEventsQueues.when_enqueuing;

public class and_a_late_batch_was_handed_over_in_between : given.two_seeded_queues
{
    async Task Establish()
    {
        await _queues.Enqueue([EventAt(9, subscribed_event_type)]);
        await _queues.SpillMatchingToCatchup([EventAt(4, subscribed_event_type)]);
        foreach (var queue in _queueGrains)
        {
            queue.ClearReceivedCalls();
        }
    }

    async Task Because()
    {
        await _queues.Enqueue([EventAt(10, subscribed_event_type)]);
        await _queues.Enqueue([EventAt(5, subscribed_event_type)]);
    }

    [Fact] async Task should_treat_the_next_new_batch_as_unbroken() => await Task.WhenAll(_queueGrains.Select(_ => _.DidNotReceive().VerifyLiveDeliveryThrough(10UL)));
    [Fact] async Task should_not_treat_a_batch_after_the_late_one_as_unbroken() => await Task.WhenAll(_queueGrains.Select(_ => _.Received(1).VerifyLiveDeliveryThrough(5UL)));
}
