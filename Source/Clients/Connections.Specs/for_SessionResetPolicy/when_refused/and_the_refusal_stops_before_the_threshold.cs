// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections.for_SessionResetPolicy.when_refused;

public class and_the_refusal_stops_before_the_threshold : given.a_connection
{
    void Because()
    {
        _policy.ReportRefusal(CurrentId);
        _clock.Advance(_reportInterval);
        _policy.ReportRefusal(CurrentId);
        _clock.Advance(TimeSpan.FromHours(1));
    }

    [Fact] void should_not_reset_the_connection() => _resets.ShouldBeEmpty();
    [Fact] void should_not_log_a_lasting_refusal() => Logs().ShouldBeEmpty();
}
