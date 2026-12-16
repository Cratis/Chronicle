// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography.X509Certificates;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Server.for_ClusterPeerCertificateValidator.given;
using Cratis.Chronicle.Server.for_ReloadingCertificate.given;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Server.for_ClusterCertificateAuthorities;

public class when_the_missing_bundle_becomes_available : an_authority_and_certificates
{
    readonly ManualTime _clock = new();
    DirectoryInfo _directory;
    ClusterCertificateAuthorities _authorities;
    X509Certificate2Collection _beforeBackoff;
    X509Certificate2Collection _afterBackoff;

    void Establish()
    {
        _directory = Directory.CreateTempSubdirectory("chronicle-authorities-");
        var path = Path.Combine(_directory.FullName, "bundle.pfx");
        _authorities = new(new Tls { CertificatePath = path }, _clock, NullLogger<Kernel>.Instance);
        _authorities.Refresh(_local);
        File.WriteAllBytes(path, new X509Certificate2Collection(_authority).Export(X509ContentType.Pkcs12)!);
    }

    void Because()
    {
        _authorities.Refresh(_local);
        _beforeBackoff = _authorities.For();
        _clock.Advance(TimeSpan.FromSeconds(5));
        _authorities.Refresh(_local);
        _afterBackoff = _authorities.For();
    }

    void Destroy()
    {
        foreach (var certificate in _afterBackoff)
        {
            certificate.Dispose();
        }

        _directory.Delete(recursive: true);
    }

    [Fact] void should_wait_for_the_retry_interval() => _beforeBackoff.Count.ShouldEqual(0);
    [Fact] void should_return_the_authority_without_leaf_rotation() => _afterBackoff.Cast<X509Certificate2>().ShouldContainOnly(_authority);
}
