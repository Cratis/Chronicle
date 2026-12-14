// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_scheduling_an_append;

public class to_a_kernel_that_supports_it : given.a_scheduled_append
{
    static readonly DateTimeOffset _due = new(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);
    ScheduleAppendResult _result;

    async Task Because() => _result = await _eventSequence.ScheduleAppend("trial:vessel-1", _due, "vessel-1", "event");

    [Fact] void should_send_the_key() => _request.Key.ShouldEqual("trial:vessel-1");
    [Fact] void should_send_when_it_is_due() => ((DateTimeOffset)_request.Due).ShouldEqual(_due);
    [Fact] void should_send_the_event_source() => _request.EventSourceId.ShouldEqual("vessel-1");
    [Fact] void should_send_the_event_type() => _request.EventType.Id.ShouldEqual("trial-ended");
    [Fact] void should_send_the_event_sequence() => _request.EventSequenceId.ShouldEqual(EventSequenceId.Log.Value);
    [Fact] void should_say_it_was_scheduled() => _result.Status.ShouldEqual(ScheduleAppendStatus.Scheduled);
    [Fact] void should_carry_the_revision() => _result.Revision.ShouldEqual(3);
    [Fact] void should_say_it_is_scheduled() => _result.IsScheduled.ShouldBeTrue();
    [Fact] void should_advertise_support() => _eventSequence.SupportsScheduledAppends.ShouldBeTrue();
}
