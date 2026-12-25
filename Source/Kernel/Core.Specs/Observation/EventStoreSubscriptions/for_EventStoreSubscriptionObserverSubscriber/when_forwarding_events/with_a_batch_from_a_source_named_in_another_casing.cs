// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

public class with_a_batch_from_a_source_named_in_another_casing : given.a_subscriber_to_a_source_registered_under_another_casing
{
    IReadOnlyList<IdempotencyKey> _batchKeys;

    async Task Establish()
    {
        await _history.Store.Save(_definition with
        {
            EventTypes = [new EventType("event-type-1", EventTypeGeneration.First), new EventType("event-type-2", EventTypeGeneration.First)]
        });
        _events = [CreateEvent(42UL, "event-type-1"), CreateEvent(43UL, "event-type-2")];
        ShareCorrelation();
        var appendMany = _appendManyResultFor;
        _appendManyResultFor = (keys, correlationId) =>
        {
            _batchKeys = keys;
            return appendMany(keys, correlationId);
        };
    }

    async Task Because()
    {
        var batch = _events;
        _result = await Forward();
        foreach (var @event in batch)
        {
            _events = [@event];
            await Forward();
        }
    }

    [Fact] void should_forward_the_events_together() => BatchAppendCalls().ShouldEqual(1);
    [Fact] void should_forward_to_the_inbox_of_the_written_name() => _inboxKey.ShouldContain("inbox-orders");
    [Fact] void should_use_the_keys_of_events_forwarded_one_by_one() => _batchKeys.ShouldEqual(ForwardingKeys());
    [Fact] void should_acknowledge_the_last_event() => _result.LastSuccessfulObservation.ShouldEqual((EventSequenceNumber)43UL);
}
