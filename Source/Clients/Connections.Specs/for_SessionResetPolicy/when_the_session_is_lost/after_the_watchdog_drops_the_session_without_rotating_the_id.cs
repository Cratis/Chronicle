// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections.for_SessionResetPolicy.when_the_session_is_lost;

public class after_the_watchdog_drops_the_session_without_rotating_the_id : given.a_connection
{
    async Task Because()
    {
        var id = CurrentId;
        _policy.ReportSessionLost(id);
        _policy.SessionDropped(id);
        _policy.ReportSessionLost(id);
        _clock.Advance(TimeSpan.FromMinutes(1));
        await AwaitTimer();
    }

    [Fact] void should_accept_another_paced_reset_for_that_id() => _resets.Skip(1).Single().ShouldEqual((CurrentId, TimeSpan.FromMinutes(1)));
}
