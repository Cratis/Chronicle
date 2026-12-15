// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionObserverSubscriber.when_forwarding_events;

public class with_a_repeated_delivery_of_the_same_source_event : given.a_subscriber_with_events
{
    ObserverSubscriberResult _first = null!;
    ObserverSubscriberResult _second = null!;
    IdempotencyKey[] _keys = null!;

    void Establish()
    {
        var inboxPositions = new Dictionary<IdempotencyKey, EventSequenceNumber>();
        _appendResultFor = (_, key, correlationId) =>
        {
            if (inboxPositions.TryGetValue(key, out var existingPosition))
            {
                return new(AppendResult.Success(correlationId, existingPosition), AppendOutcome.AlreadyAppended);
            }

            EventSequenceNumber nextPosition = (ulong)inboxPositions.Count;
            inboxPositions.Add(key, nextPosition);
            return new(AppendResult.Success(correlationId, nextPosition));
        };
    }

    async Task Because()
    {
        _first = await Forward();
        _second = await Forward();
        _keys = ForwardingKeys().ToArray();
    }

    [Fact] void should_report_success_on_the_first_delivery() => _first.State.ShouldEqual(ObserverSubscriberState.Ok);
    [Fact] void should_report_success_on_redelivery() => _second.State.ShouldEqual(ObserverSubscriberState.Ok);
    [Fact] void should_acknowledge_the_end_of_the_source_batch() => _first.LastSuccessfulObservation.ShouldEqual(_events[^1].Context.SequenceNumber);
    [Fact] void should_acknowledge_the_same_source_position_on_redelivery() => _second.LastSuccessfulObservation.ShouldEqual(_first.LastSuccessfulObservation);
    [Fact] void should_reuse_each_events_key_on_redelivery() => _keys.Take(_events.Length).SequenceEqual(_keys.Skip(_events.Length)).ShouldBeTrue();
    [Fact] void should_use_a_different_key_for_each_source_event() => _keys.Distinct().Count().ShouldEqual(_events.Length);
    [Fact] void should_name_each_source_sequence_number_in_its_key() => _keys.Take(_events.Length)
        .Zip(_events, (key, @event) => key.Value.EndsWith($"-{@event.Context.SequenceNumber}", StringComparison.Ordinal))
        .All(matches => matches).ShouldBeTrue();
}
