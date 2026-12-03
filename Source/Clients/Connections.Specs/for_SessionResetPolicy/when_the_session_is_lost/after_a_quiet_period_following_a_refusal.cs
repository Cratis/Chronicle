// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Connections.for_SessionResetPolicy.when_the_session_is_lost;

public class after_a_quiet_period_following_a_refusal : given.a_connection_after_a_brief_refusal
{
    void Because()
    {
        _clock.Advance(TimeSpan.FromMinutes(19));
        _policy.ReportSessionLost(CurrentId);
    }

    [Fact] void should_request_the_reset_immediately() => _resets.Skip(1).Single().ShouldEqual((CurrentId, TimeSpan.FromMinutes(20)));
    [Fact] void should_not_schedule_a_timer() => _clock.TimerDueTimes.ShouldBeEmpty();
    [Fact] void should_warn_instead_of_escalating() => Logs().Select(log => log.Level).ShouldEqual([LogLevel.Warning, LogLevel.Warning]);
    [Fact] void should_return_to_the_first_interval() => ((TimeSpan)Logs().Last().State.Single(arg => arg.Key == "Interval").Value).ShouldEqual(TimeSpan.FromMinutes(25));
}
