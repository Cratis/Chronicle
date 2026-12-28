// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.EventSequences.for_AppendedEventsQueues.when_enqueuing;

public class and_it_is_the_first_batch_of_the_activation : given.two_seeded_queues
{
    readonly List<string> _calls = [];

    void Establish()
    {
        _queueGrains[0].VerifyLiveDeliveryThrough(Arg.Any<EventSequenceNumber>()).Returns(_ => Record("verify"));
        _queueGrains[0].Enqueue(Arg.Any<IEnumerable<AppendedEvent>>()).Returns(_ => Record("enqueue"));
    }

    async Task Because() => await _queues.Enqueue([EventAt(11, subscribed_event_type)]);

    Task Record(string call)
    {
        _calls.Add(call);
        return Task.CompletedTask;
    }

    [Fact] async Task should_have_every_queue_verify_its_subscriptions() => await Task.WhenAll(_queueGrains.Select(_ => _.Received(1).VerifyLiveDeliveryThrough(11UL)));
    [Fact] void should_ask_for_the_verification_before_the_delivery() => _calls.SequenceEqual(["verify", "enqueue"]).ShouldBeTrue();
}
