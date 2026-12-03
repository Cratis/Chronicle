// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Connections.for_SessionResetPolicy.when_the_session_is_lost;

public class and_a_reset_was_made_recently : given.a_connection
{
    int _resetsBeforeDue;

    protected override SessionResetOptions Options => new();

    async Task Because()
    {
        _policy.ReportSessionLost(CurrentId);
        await NextId();
        _policy.ReportSessionLost(CurrentId);
        _policy.ReportSessionLost(CurrentId);
        _clock.Advance(TimeSpan.FromSeconds(59));
        _resetsBeforeDue = _resets.Count;
        _clock.Advance(TimeSpan.FromSeconds(1));
        await AwaitTimer();
    }

    [Fact] void should_not_request_the_second_reset_early() => _resetsBeforeDue.ShouldEqual(1);
    [Fact] void should_request_one_reset_when_the_interval_ends() => _resets.Skip(1).Single().ShouldEqual((CurrentId, TimeSpan.FromMinutes(1)));
    [Fact] void should_log_the_delay_and_escalate_the_repeat_reset() => Logs().Select(log => log.Level).ShouldEqual([LogLevel.Warning, LogLevel.Information, LogLevel.Error]);
}
