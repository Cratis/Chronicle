// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
using Microsoft.Extensions.Logging;
namespace Cratis.Chronicle.Server.for_ReloadingCertificateRefresher;

public class when_ticking_with_a_certificate_close_to_expiry : given.a_refresher
{
    void Because()
    {
        var refresher = new ReloadingCertificateRefresher(_reloading, TimeSpan.FromSeconds(30), TimeProvider.System, _logger);
        refresher.Tick();
        refresher.Tick();
    }

    [Fact] void should_warn_once() => _logger.Entries.Count(_ => _.Level == LogLevel.Warning).ShouldEqual(1);
    [Fact] void should_not_log_an_error() => _logger.Entries.Count(_ => _.Level >= LogLevel.Error).ShouldEqual(0);
}
