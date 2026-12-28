// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections.for_SessionResetPolicy.when_refused;

public abstract class and_a_paced_reset_becomes_obsolete : given.a_connection
{
    protected abstract Task InvalidateReset();

    async Task Because()
    {
        _policy.ReportSessionLost(CurrentId);
        await NextId();
        _policy.ReportSessionLost(CurrentId);
        _clock.Advance(TimeSpan.FromMinutes(1));
        await AwaitTimer();
        await NextId();
        _policy.ReportSessionLost(CurrentId);
        _clock.Advance(TimeSpan.FromMinutes(2));
        await AwaitTimer();
        await NextId();
        RefuseForTwoMinutes();
        await InvalidateReset();
        _clock.Advance(TimeSpan.FromMinutes(2));
        await AwaitTimer();
    }

    [Fact] public void should_not_request_the_obsolete_reset() => _resets.Count.ShouldEqual(3);
}
