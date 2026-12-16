// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Server.for_ReloadingCertificateRefresher;

public class when_an_after_refresh_step_throws : given.a_refresher
{
    int _secondStepCalls;
    int _ticks;

    void Because()
    {
        using var refresher = new ReloadingCertificateRefresher(
            _reloading,
            TimeSpan.FromSeconds(30),
            TimeProvider.System,
            _logger,
            [
                _ => throw new InvalidOperationException("step blew up"),
                _ => _secondStepCalls++
            ]);
        refresher.Tick();
        _ticks++;
        refresher.Tick();
        _ticks++;
    }

    [Fact] void should_still_run_the_other_step_each_tick() => _secondStepCalls.ShouldEqual(2);
    [Fact] void should_keep_ticking() => _ticks.ShouldEqual(2);
}
