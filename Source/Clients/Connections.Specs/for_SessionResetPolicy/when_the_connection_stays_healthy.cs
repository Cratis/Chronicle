// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Connections.for_SessionResetPolicy;

public class when_the_connection_stays_healthy : given.a_connection
{
    readonly List<TimeSpan> _subsequentIntervals = [];

    async Task Because()
    {
        _policy.ReportSessionLost(CurrentId);
        await NextId();
        _policy.ReportSessionLost(CurrentId);
        _clock.Advance(TimeSpan.FromMinutes(1));
        await AwaitTimer();
        await NextId();
        _clock.Advance(TimeSpan.FromMinutes(10));
        _policy.ReportSessionLost(CurrentId);
        _subsequentIntervals.AddRange(Logs().Where(log => log.Level is LogLevel.Warning or LogLevel.Error)
            .Select(log => (TimeSpan)log.State.Single(arg => arg.Key == "Interval").Value));
    }

    [Fact] void should_return_to_the_first_interval() => _subsequentIntervals.ShouldEqual([TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(1)]);
    [Fact] void should_warn_rather_than_escalate_after_the_healthy_period() => Logs().Last().Level.ShouldEqual(LogLevel.Warning);
}
