// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ScheduledAppends.for_ScheduledAppends.when_cancelling;

public class a_schedule_that_was_delivered : given.a_scheduled_appends_grain
{
    CancelScheduledAppendResult _result;

    async Task Establish()
    {
        await Schedule(_now);
        await _grain.Wake();
    }

    async Task Because() => _result = await _grain.Cancel(EventSequenceId, Key);

    [Fact] void should_say_it_was_already_delivered() => _result.Status.ShouldEqual(CancelScheduledAppendStatus.Delivered);
}
