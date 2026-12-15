// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_with_schedules;

public class to_a_kernel_without_the_capability : given.a_scheduled_append
{
    static readonly DateTimeOffset _due = new(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);
    Exception _exception;

    void Establish() => _appendWithSchedulesAdvertised = false;

    async Task Because() => _exception = await Catch.Exception(() => _eventSequence.AppendManyWithSchedules(
        [new EventForEventSourceId("vessel-1", "granted")],
        [new ScheduledEvent("trial:vessel-1", _due, new EventForEventSourceId("vessel-1", "expired"))]));

    [Fact] void should_refuse_as_not_supported() => _exception.ShouldBeOfExactType<ScheduledAppendsNotSupported>();
    [Fact] void should_send_nothing() => _appendRequest.ShouldBeNull();
}
