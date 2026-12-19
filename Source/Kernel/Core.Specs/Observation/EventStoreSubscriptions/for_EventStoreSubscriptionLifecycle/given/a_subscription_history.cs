// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionLifecycle.given;

public class a_subscription_history : Specification
{
    protected IEventSerializer _serializer;

    void Establish() => _serializer = Substitute.For<IEventSerializer>();

    protected AppendedEvent Added(EventSequenceNumber sequenceNumber, EventStoreSubscriptionAdded registration)
    {
        var @event = EventAt<EventStoreSubscriptionAdded>(sequenceNumber);
        _serializer.Deserialize(@event).Returns(registration);
        return @event;
    }

    protected static AppendedEvent EventAt<T>(EventSequenceNumber sequenceNumber)
    {
        var @event = AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(typeof(T).GetEventType(), sequenceNumber);
        return @event with { Context = @event.Context with { EventStore = "target", Namespace = EventStoreNamespaceName.Default, EventSourceId = "subscription" } };
    }

    protected static AppendedEvent Redact(AppendedEvent @event)
    {
        var marker = AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(new(GlobalEventTypes.Redaction, 1), @event.Context.SequenceNumber);
        ((IDictionary<string, object?>)marker.Content)[RedactionEventContent.OriginalEventTypeField] = @event.Context.EventType.Id.Value;
        return marker with { Context = @event.Context with { EventType = marker.Context.EventType } };
    }
}
