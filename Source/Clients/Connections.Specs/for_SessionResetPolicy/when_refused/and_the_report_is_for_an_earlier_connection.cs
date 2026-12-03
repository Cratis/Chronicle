// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections.for_SessionResetPolicy.when_refused;

public class and_the_report_is_for_an_earlier_connection : given.a_connection
{
    async Task Because()
    {
        var oldId = CurrentId;
        _policy.ReportRefusal(oldId);
        _clock.Advance(_reportInterval);
        _policy.ReportRefusal(oldId);
        await NextId();
        _clock.Advance(_reportInterval);
        _policy.ReportRefusal(oldId);
        _policy.ReportSessionLost(oldId);
        _policy.ReportRefusal(CurrentId);
    }

    [Fact] void should_ignore_reports_for_the_old_id() => _resets.ShouldBeEmpty();
    [Fact] void should_not_carry_the_refusal_to_the_new_id() => Logs().ShouldBeEmpty();
}
