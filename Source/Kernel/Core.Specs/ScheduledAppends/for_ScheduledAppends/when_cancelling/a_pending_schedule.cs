// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.ScheduledAppends;

namespace Cratis.Chronicle.ScheduledAppends.for_ScheduledAppends.when_cancelling;

public class a_pending_schedule : given.a_scheduled_appends_grain
{
    CancelScheduledAppendResult _result;

    async Task Establish() => await Schedule(_now.AddDays(14));

    async Task Because()
    {
        _result = await _grain.Cancel(EventSequenceId, Key);
        _clock.Now = _now.AddDays(15);
        await _grain.Wake();
    }

    [Fact] void should_say_it_was_cancelled() => _result.Status.ShouldEqual(CancelScheduledAppendStatus.Cancelled);
    [Fact] async Task should_mark_it_cancelled() => (await _schedules.Get(EventSequenceId, Key))!.State.ShouldEqual(ScheduledAppendState.Cancelled);
    [Fact] async Task should_never_append_the_event() => await _sequence.DidNotReceiveWithAnyArgs().AppendWithIdempotencyKey(default!, default!, default, default!, default!, default!);
    [Fact] async Task should_remove_the_reminder_when_nothing_is_outstanding() => (await _silo.ReminderRegistry.GetReminder(_grain.GetGrainId(), "scheduled-appends-wake")).ShouldBeNull();
}
