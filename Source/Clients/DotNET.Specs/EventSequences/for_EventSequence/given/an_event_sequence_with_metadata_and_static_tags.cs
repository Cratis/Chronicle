// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.given;

public class an_event_sequence_with_metadata_and_static_tags : an_event_sequence_with_metadata
{
    void Establish()
    {
        _eventTypes.HasFor(typeof(FirstEvent)).Returns(true);
        _eventTypes.GetEventTypeFor(typeof(FirstEvent)).Returns(new EventType("first-event", EventTypeGeneration.First));
        _eventTypes.HasFor(typeof(SecondEvent)).Returns(true);
        _eventTypes.GetEventTypeFor(typeof(SecondEvent)).Returns(new EventType("second-event", EventTypeGeneration.First));
    }

    [Tag("first")]
    protected record FirstEvent(string Value);

    [Tag("second")]
    protected record SecondEvent(string Value);
}
