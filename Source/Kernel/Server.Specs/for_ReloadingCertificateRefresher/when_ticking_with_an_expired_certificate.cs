// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
using System.Security.Cryptography.X509Certificates;
using Microsoft.Extensions.Logging;
namespace Cratis.Chronicle.Server.for_ReloadingCertificateRefresher;

public class when_ticking_with_an_expired_certificate : given.a_refresher
{
    protected override X509Certificate2 CreateCertificate() =>
        for_ReloadingCertificate.given.TestCertificates.Create("CN=old", DateTimeOffset.UtcNow.AddDays(-10), DateTimeOffset.UtcNow.AddDays(-1));

    void Because() => new ReloadingCertificateRefresher(_reloading, TimeSpan.FromSeconds(30), TimeProvider.System, _logger).Tick();

    [Fact] void should_log_an_error() => _logger.Entries.Count(_ => _.Level == LogLevel.Error).ShouldEqual(1);
}
