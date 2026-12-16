// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography.X509Certificates;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Server.for_ReloadingCertificate.given;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Server.for_ReloadingCertificateRefresher;

public class when_a_certificate_rotates_and_one_tick_runs : given.a_refresher
{
    int _loads;
    string _loadedFor;
    X509Certificate2 _authority;
    ClusterCertificateAuthorities _authorities;
    X509Certificate2Collection _before;
    X509Certificate2Collection _after;
    X509Certificate2 _replacement;

    void Establish()
    {
        _authority = TestCertificates.Create("CN=authority", DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));
        _authorities = new(
            new Tls { CertificatePath = _path, CertificatePassword = "pw" },
            TimeProvider.System,
            NullLogger<Kernel>.Instance,
            (_, _) =>
            {
                _loads++;
                _loadedFor = _reloading.Current.Thumbprint;
                return [_authority];
            });
        _authorities.Refresh(_reloading.Current);
        _before = _authorities.For();
        _loads = 0;
        _replacement = TestCertificates.Create("CN=replacement", DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));
        File.WriteAllBytes(_path, _replacement.Export(X509ContentType.Pkcs12, "pw"));
    }

    void Because()
    {
        using var refresher = new ReloadingCertificateRefresher(
            _reloading,
            TimeSpan.FromSeconds(30),
            TimeProvider.System,
            _logger,
            [_authorities.Refresh]);
        refresher.Tick();
        _after = _authorities.For();
    }

    void Destroy()
    {
        _authority.Dispose();
        _replacement.Dispose();
    }

    [Fact] void should_have_served_the_old_bundle_before_the_tick() => _before.Count.ShouldEqual(1);
    [Fact] void should_load_once_in_the_same_tick() => _loads.ShouldEqual(1);
    [Fact] void should_load_for_the_freshly_swapped_leaf() => _loadedFor.ShouldEqual(_replacement.Thumbprint);
    [Fact] void should_return_the_new_bundle() => _after.Count.ShouldEqual(1);
}
