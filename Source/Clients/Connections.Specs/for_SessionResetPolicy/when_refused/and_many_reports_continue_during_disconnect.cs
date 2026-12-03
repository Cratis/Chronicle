// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Connections.for_SessionResetPolicy.when_refused;

public class and_many_reports_continue_during_disconnect : given.a_connection
{
    async Task Because()
    {
        var id = CurrentId;
        var disconnectStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseDisconnect = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _lifecycle.OnDisconnected += () =>
        {
            disconnectStarted.SetResult();
            return releaseDisconnect.Task;
        };

        _policy.ReportRefusal(id);
        _clock.Advance(_reportInterval);
        _policy.ReportRefusal(id);
        _clock.Advance(_reportInterval);
        Parallel.For(0, 100, _ => _policy.ReportRefusal(id));

        // Simulate the watchdog consuming the request before the disconnect callbacks complete.
        var disconnect = NextId();
        try
        {
            await disconnectStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
            Parallel.For(0, 100, _ => _policy.ReportRefusal(id));
            _policy.ReportSessionLost(id);
        }
        finally
        {
            releaseDisconnect.SetResult();
            await disconnect.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
        }
    }

    [Fact] void should_request_exactly_one_reset() => _resets.Count.ShouldEqual(1);
    [Fact] void should_wait_for_the_refusal_threshold() => _resets.Single().Time.ShouldEqual(TimeSpan.FromMinutes(2));
}
