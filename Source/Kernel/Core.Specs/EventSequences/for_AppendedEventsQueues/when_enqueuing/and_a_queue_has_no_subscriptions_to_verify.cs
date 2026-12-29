// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.EventSequences.for_AppendedEventsQueues.when_enqueuing;

/// <summary>
/// A queue that a rolling upgrade has just moved to a new silo has no subscriptions, and one on an old silo cannot read the call.
/// </summary>
public class and_a_queue_has_no_subscriptions_to_verify : given.two_seeded_queues
{
    void Establish() => _queueGrains[1].GetSubscriptions().Returns([]);

    async Task Because() => await _queues.Enqueue([EventAt(11, subscribed_event_type)]);

    [Fact] async Task should_not_tell_it_to_verify() => await _queueGrains[1].DidNotReceive().VerifyLiveDeliveryThrough(Arg.Any<EventSequenceNumber>());
    [Fact] async Task should_tell_the_other_queue_to_verify() => await _queueGrains[0].Received(1).VerifyLiveDeliveryThrough(11UL);
    [Fact] async Task should_deliver_to_every_queue() => await Task.WhenAll(_queueGrains.Select(_ => _.Received(1).Enqueue(Arg.Any<IEnumerable<AppendedEvent>>())));
}
