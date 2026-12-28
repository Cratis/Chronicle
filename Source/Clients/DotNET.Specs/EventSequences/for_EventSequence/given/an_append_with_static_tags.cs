// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.given;

public class an_append_with_static_tags : an_event_sequence_with_append_notifications
{
    void Establish()
    {
        _eventTypes.HasFor(typeof(TaggedEvent)).Returns(true);
        _eventTypes.GetEventTypeFor(typeof(TaggedEvent)).Returns(new EventType("tagged-event", EventTypeGeneration.First));
        _eventSerializer.Serialize(Arg.Any<TaggedEvent>()).Returns(new JsonObject());
    }

    [Tag("static")]
    protected record TaggedEvent(string Value);
}
