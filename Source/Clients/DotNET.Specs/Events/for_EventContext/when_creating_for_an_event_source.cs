// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Events.for_EventContext;

public class when_creating_for_an_event_source : Specification
{
    readonly EventSourceId _source = EventSourceId.New();
    readonly DateTimeOffset _occurred = DateTimeOffset.UnixEpoch;
    EventContext _defaultContext;
    EventContext _explicitContext;

    void Because()
    {
        _defaultContext = EventContext.For(_source);
        _explicitContext = EventContext.For(_source, _occurred, new EventSequenceNumber(42));
    }

    [Fact]
    void should_default_to_an_unpersisted_event_at_a_utc_time()
    {
        _defaultContext.EventSourceId.ShouldEqual(_source);
        _defaultContext.SequenceNumber.ShouldEqual(EventSequenceNumber.Unavailable);
        _defaultContext.Occurred.Offset.ShouldEqual(TimeSpan.Zero);
    }

    [Fact]
    void should_preserve_the_supplied_time_and_position()
    {
        _explicitContext.Occurred.ShouldEqual(_occurred);
        _explicitContext.SequenceNumber.ShouldEqual(new EventSequenceNumber(42));
    }
}
