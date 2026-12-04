// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Auditing;

namespace Cratis.Chronicle.Events.for_EventSerializer;

public class when_serializing_redacted_events_for_two_stores : Specification
{
    const string FirstId = "first-event-type";
    const string SecondId = "second-event-type";

    EventSerializer _first;
    EventSerializer _second;
    JsonSerializerOptions _common;
    EventRedacted _firstResult;
    EventRedacted _secondResult;

    void Establish()
    {
        _common = new JsonSerializerOptions();
        _first = SerializerFor(FirstId, typeof(string));
        _second = SerializerFor(SecondId, typeof(int));
    }

    async Task Because()
    {
        var firstJson = await _first.Serialize(Redacted(typeof(string)));
        var secondJson = await _second.Serialize(Redacted(typeof(int)));
        _firstResult = (EventRedacted)await _first.Deserialize(typeof(EventRedacted), firstJson);
        _secondResult = (EventRedacted)await _second.Deserialize(typeof(EventRedacted), secondJson);
    }

    EventSerializer SerializerFor(string id, Type clrType)
    {
        var artifacts = Substitute.For<IClientArtifactsProvider>();
        artifacts.AdditionalEventInformationProviders.Returns([]);
        var eventTypes = Substitute.For<IEventTypes>();
        eventTypes.HasFor(new EventTypeId(id)).Returns(true);
        eventTypes.GetClrTypeFor(new EventTypeId(id)).Returns(clrType);
        eventTypes.GetEventTypeFor(clrType).Returns(new EventType(id, EventTypeGeneration.First));
        return new EventSerializer(artifacts, Substitute.For<IClientArtifactsActivator>(), eventTypes, _common);
    }

    static EventRedacted Redacted(Type original) => new("reason", original, DateTimeOffset.UtcNow, Guid.NewGuid(), [new Causation(DateTimeOffset.UtcNow, "type", new Dictionary<string, string>())], [Guid.NewGuid()]);

    [Fact] void should_share_the_serializer_options_between_the_stores() => _first.SerializerOptions.ShouldBeSame(_second.SerializerOptions);
    [Fact] void should_map_the_first_store_event_type_with_the_first_store() => _firstResult.OriginalEventType.ShouldEqual(typeof(string));
    [Fact] void should_map_the_second_store_event_type_with_the_second_store() => _secondResult.OriginalEventType.ShouldEqual(typeof(int));
}
