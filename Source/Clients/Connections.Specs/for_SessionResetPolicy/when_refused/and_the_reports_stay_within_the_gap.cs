// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections.for_SessionResetPolicy.when_refused;

public class and_the_reports_stay_within_the_gap : given.a_connection
{
    protected override SessionResetOptions Options => new() { ResetOnLastingRefusal = true, RefusalThreshold = TimeSpan.FromMinutes(3) };

    void Because()
    {
        _policy.ReportRefusal(CurrentId);
        _clock.Advance(TimeSpan.FromMinutes(2));
        _policy.ReportRefusal(CurrentId);
        _clock.Advance(TimeSpan.FromMinutes(1));
        _policy.ReportRefusal(CurrentId);
    }

    [Fact] void should_accumulate_reports_without_requiring_continuous_refusals() => _resets.Single().Time.ShouldEqual(TimeSpan.FromMinutes(3));
}
