// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.EventSequences.for_AppendedEventsQueues.when_enqueuing;

/// <summary>
/// The event sequence sends every observer to catch-up when the hand-over fails, so the failure must reach it.
/// </summary>
public class and_a_queue_cannot_be_told_to_verify : given.two_seeded_queues
{
    Exception _error;

    void Establish() => _queueGrains[1].VerifyLiveDeliveryThrough(Arg.Any<EventSequenceNumber>()).Returns(Task.FromException(new TimeoutException()));

    async Task Because() => _error = await Catch.Exception(async () => await _queues.Enqueue([EventAt(11, subscribed_event_type)]));

    [Fact] void should_fail_the_hand_over() => _error.ShouldNotBeNull();
    [Fact] async Task should_not_deliver_to_any_queue() => await Task.WhenAll(_queueGrains.Select(_ => _.DidNotReceive().Enqueue(Arg.Any<IEnumerable<AppendedEvent>>())));
}
