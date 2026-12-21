// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSources;
using Cratis.Chronicle.EventSources.for_EventSources;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_with_schedules;

public class through_an_unknown_event_source : given.a_scheduled_append
{
    static readonly DateTimeOffset _due = new(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);
    Exception _exception;

    async Task Because() => _exception = await Catch.Exception(() => _eventSequence.AppendManyWithSchedules(
        [new EventForEventSourceId("vessel-1", "granted")],
        [new ScheduledEvent("trial:vessel-1", _due, new EventForEventSourceId("vessel-1", "expired") { EventSource = typeof(OrderEventSource) })]));

    [Fact] void should_throw_unknown_event_source() => _exception.ShouldBeOfExactType<UnknownEventSource>();
    [Fact] void should_not_send_anything() => _appendRequest.ShouldBeNull();
}
