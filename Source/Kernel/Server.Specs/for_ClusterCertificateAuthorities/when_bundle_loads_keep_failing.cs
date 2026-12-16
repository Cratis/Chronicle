// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography.X509Certificates;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Server.for_ClusterPeerCertificateValidator.given;
using Cratis.Chronicle.Server.for_ReloadingCertificate.given;
using Microsoft.Extensions.Logging;
using NSubstitute.ExceptionExtensions;

namespace Cratis.Chronicle.Server.for_ClusterCertificateAuthorities;

public class when_bundle_loads_keep_failing : an_authority_and_certificates
{
    readonly ManualTime _clock = new();
    readonly ILogger<Kernel> _logger = Substitute.For<ILogger<Kernel>>();
    ClusterCertificateAuthorities _authorities;
    int _warningsBeforeRotation;

    void Establish()
    {
        var tls = new Tls { CertificatePath = "bundle.pfx" };
        var load = Substitute.For<Func<string, string?, X509Certificate2Collection>>();
        load(tls.CertificatePath, null).Throws(new UnauthorizedAccessException());
        _logger.IsEnabled(LogLevel.Warning).Returns(true);
        _authorities = new(tls, _clock, _logger, load);
    }

    void Because()
    {
        _authorities.Refresh(_local);
        _authorities.Refresh(_local);
        _clock.Advance(TimeSpan.FromSeconds(5));
        _authorities.Refresh(_local);
        _warningsBeforeRotation = WarningCount();

        _authorities.Refresh(_unrelated);
        _clock.Advance(TimeSpan.FromSeconds(5));
        _authorities.Refresh(_unrelated);
        _authorities.Refresh(_local);
    }

    [Fact] void should_only_warn_once_for_retries_with_the_same_leaf() => _warningsBeforeRotation.ShouldEqual(1);
    [Fact] void should_warn_once_for_each_distinct_leaf() => WarningCount().ShouldEqual(2);

    int WarningCount() => _logger.ReceivedCalls().Count(call =>
        call.GetMethodInfo().Name == nameof(ILogger.Log) && call.GetArguments()[0] is LogLevel.Warning);
}
