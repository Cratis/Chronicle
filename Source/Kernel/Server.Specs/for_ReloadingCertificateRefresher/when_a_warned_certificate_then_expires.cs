// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
using Microsoft.Extensions.Logging;
namespace Cratis.Chronicle.Server.for_ReloadingCertificateRefresher;

public class when_a_warned_certificate_then_expires : given.a_refresher
{
    void Because()
    {
        var clock = new Clock(DateTimeOffset.UtcNow);
        var refresher = new ReloadingCertificateRefresher(_reloading, TimeSpan.FromSeconds(30), clock, _logger);
        refresher.Tick();
        clock.Now = clock.Now.AddDays(6);
        refresher.Tick();
    }

    [Fact] void should_warn_once() => _logger.Entries.Count(_ => _.Level == LogLevel.Warning).ShouldEqual(1);
    [Fact] void should_log_the_error_right_away() => _logger.Entries.Count(_ => _.Level == LogLevel.Error).ShouldEqual(1);

    sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
