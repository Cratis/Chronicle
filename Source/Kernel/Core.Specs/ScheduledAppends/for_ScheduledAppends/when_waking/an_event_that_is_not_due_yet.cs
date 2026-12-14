// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.ScheduledAppends;

namespace Cratis.Chronicle.ScheduledAppends.for_ScheduledAppends.when_waking;

public class an_event_that_is_not_due_yet : given.a_scheduled_appends_grain
{
    async Task Establish()
    {
        await Schedule(_now.AddDays(14));
        _clock.Now = _now.AddDays(14).AddSeconds(-1);
    }

    async Task Because() => await _grain.Wake();

    [Fact] async Task should_not_append_anything() => await _sequence.DidNotReceiveWithAnyArgs().AppendWithIdempotencyKey(default!, default!, default, default!, default!, default!);
    [Fact] async Task should_leave_it_pending() => (await _schedules.Get(EventSequenceId, Key))!.State.ShouldEqual(ScheduledAppendState.Pending);
}
