// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences.for_AppendedEventsQueues.when_spilling_committed_events;

public class and_recovered_events_have_a_missing_event_between_them : given.two_seeded_queues
{
    async Task Establish()
    {
        await _queues.Enqueue([EventAt(9, subscribed_event_type)]);
        foreach (var queue in _queueGrains)
        {
            queue.ClearReceivedCalls();
        }
    }

    async Task Because() => await _queues.SpillMatchingToCatchup([EventAt(10, subscribed_event_type), EventAt(12, subscribed_event_type)]);

    [Fact] async Task should_have_every_queue_verify_its_subscriptions() => await Task.WhenAll(_queueGrains.Select(_ => _.Received(1).VerifyLiveDeliveryThrough(12UL)));
}
