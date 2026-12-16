// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Server.for_ClusterPeerCertificateValidator.given;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Server.for_ClusterCertificateAuthorities;

public class when_getting_authorities_before_any_refresh : an_authority_and_certificates
{
    int _loads;
    ClusterCertificateAuthorities _authorities;
    X509Certificate2Collection _beforeRefresh;
    X509Certificate2Collection _afterFailedRefresh;

    void Establish() => _authorities = new(
        new Tls { CertificatePath = "bundle.pfx" },
        TimeProvider.System,
        NullLogger<Kernel>.Instance,
        (_, _) =>
        {
            _loads++;
            throw new CryptographicException("unreadable");
        });

    void Because()
    {
        _beforeRefresh = _authorities.For();
        _authorities.Refresh(_local);
        _afterFailedRefresh = _authorities.For();
    }

    [Fact] void should_not_load_on_get() => _loads.ShouldEqual(1);
    [Fact] void should_be_empty_before_refresh() => _beforeRefresh.Count.ShouldEqual(0);
    [Fact] void should_stay_empty_when_the_load_fails() => _afterFailedRefresh.Count.ShouldEqual(0);
}
