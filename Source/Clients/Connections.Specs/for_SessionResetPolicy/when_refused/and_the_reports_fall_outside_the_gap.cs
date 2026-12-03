// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections.for_SessionResetPolicy.when_refused;

public class and_the_reports_fall_outside_the_gap : given.a_connection
{
    void Because()
    {
        _policy.ReportRefusal(CurrentId);
        _clock.Advance(_reportInterval);
        _policy.ReportRefusal(CurrentId);

        // Each interval is too short on its own, and the long gaps prevent combining them.
        for (var interval = 0; interval < 3; interval++)
        {
            _clock.Advance(TimeSpan.FromMinutes(2) + TimeSpan.FromSeconds(1));
            _policy.ReportRefusal(CurrentId);
            _clock.Advance(_reportInterval);
            _policy.ReportRefusal(CurrentId);
        }
    }

    [Fact] void should_not_reset_from_separate_windows() => _resets.ShouldBeEmpty();
    [Fact] void should_not_log_a_lasting_refusal() => Logs().ShouldBeEmpty();
}
