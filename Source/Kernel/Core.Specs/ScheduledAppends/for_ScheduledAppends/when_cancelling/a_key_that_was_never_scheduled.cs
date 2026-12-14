// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ScheduledAppends.for_ScheduledAppends.when_cancelling;

public class a_key_that_was_never_scheduled : given.a_scheduled_appends_grain
{
    CancelScheduledAppendResult _result;

    async Task Because() => _result = await _grain.Cancel(EventSequenceId, "unknown");

    [Fact] void should_say_it_was_not_found() => _result.Status.ShouldEqual(CancelScheduledAppendStatus.NotFound);
}
