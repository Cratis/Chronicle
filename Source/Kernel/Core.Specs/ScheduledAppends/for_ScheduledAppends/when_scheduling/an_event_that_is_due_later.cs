// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.ScheduledAppends;

namespace Cratis.Chronicle.ScheduledAppends.for_ScheduledAppends.when_scheduling;

public class an_event_that_is_due_later : given.a_scheduled_appends_grain
{
    ScheduleAppendResult _result;

    async Task Because() => _result = await Schedule(_now.AddDays(14));

    [Fact] void should_say_it_was_scheduled() => _result.Status.ShouldEqual(ScheduleAppendStatus.Scheduled);
    [Fact] void should_be_the_first_revision() => _result.Revision.ShouldEqual(1);
    [Fact] async Task should_store_it_as_pending() => (await _schedules.Get(EventSequenceId, Key))!.State.ShouldEqual(ScheduledAppendState.Pending);
    [Fact] async Task should_store_when_it_is_due() => (await _schedules.Get(EventSequenceId, Key))!.Due.ShouldEqual(_now.AddDays(14));
    [Fact] async Task should_not_append_anything() => await _sequence.DidNotReceiveWithAnyArgs().AppendWithIdempotencyKey(default!, default!, default, default!, default!, default!);
    [Fact] async Task should_register_the_reminder_that_keeps_it_durable() => (await _silo.ReminderRegistry.GetReminder(_grain.GetGrainId(), "scheduled-appends-wake")).ShouldNotBeNull();
}
