// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Connections.for_SessionResetPolicy.when_the_session_is_lost;

public class soon_after_a_refusal : given.a_connection_after_a_brief_refusal
{
    int _resetsBeforeDue;

    async Task Because()
    {
        _clock.Advance(TimeSpan.FromMinutes(5));
        _policy.ReportSessionLost(CurrentId);
        _resetsBeforeDue = _resets.Count;
        _clock.Advance(TimeSpan.FromMinutes(19));
        await AwaitTimer();
    }

    [Fact] void should_not_reset_while_the_window_is_open() => _resetsBeforeDue.ShouldEqual(1);
    [Fact] void should_reset_when_the_window_ends() => _resets.Skip(1).Single().ShouldEqual((CurrentId, TimeSpan.FromMinutes(25)));
    [Fact] void should_log_the_delay_and_escalate_the_repeat_reset() => Logs().Select(log => log.Level).ShouldEqual([LogLevel.Warning, LogLevel.Information, LogLevel.Error]);
}
