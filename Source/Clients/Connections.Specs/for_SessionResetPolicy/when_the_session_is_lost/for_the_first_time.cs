// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections.for_SessionResetPolicy.when_the_session_is_lost;

public class for_the_first_time : given.a_connection
{
    protected override SessionResetOptions Options => new();

    void Because() => _policy.ReportSessionLost(CurrentId);

    [Fact] void should_request_the_reset_synchronously_at_time_zero() => _resets.Single().ShouldEqual((CurrentId, TimeSpan.Zero));
    [Fact] void should_not_add_a_timer_hop() => _clock.TimerDueTimes.ShouldBeEmpty();
}
