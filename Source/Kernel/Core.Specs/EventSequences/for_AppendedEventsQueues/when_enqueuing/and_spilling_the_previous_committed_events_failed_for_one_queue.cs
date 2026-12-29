// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.EventSequences.for_AppendedEventsQueues.when_enqueuing;

public class and_spilling_the_previous_committed_events_failed_for_one_queue : given.two_seeded_queues
{
    async Task Establish()
    {
        await _queues.Enqueue([EventAt(9, subscribed_event_type)]);
        _queueGrains[1].SpillMatchingToCatchup(Arg.Any<IEnumerable<AppendedEvent>>()).Returns(Task.FromException(new TimeoutException()));
        await Catch.Exception(async () => await _queues.SpillMatchingToCatchup([EventAt(10, subscribed_event_type)]));
        foreach (var queue in _queueGrains)
        {
            queue.ClearReceivedCalls();
        }
    }

    async Task Because() => await _queues.Enqueue([EventAt(11, subscribed_event_type)]);

    [Fact] async Task should_have_every_queue_verify_its_subscriptions() => await Task.WhenAll(_queueGrains.Select(_ => _.Received(1).VerifyLiveDeliveryThrough(11UL)));
}
