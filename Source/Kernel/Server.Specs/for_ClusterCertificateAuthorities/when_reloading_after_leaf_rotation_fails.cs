// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Server.for_ClusterPeerCertificateValidator.given;
using Cratis.Chronicle.Server.for_ReloadingCertificate.given;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute.ExceptionExtensions;

namespace Cratis.Chronicle.Server.for_ClusterCertificateAuthorities;

public class when_reloading_after_leaf_rotation_fails : an_authority_and_certificates
{
    ClusterCertificateAuthorities _authorities;
    X509Certificate2Collection _bundle;

    void Establish()
    {
        var tls = new Tls { CertificatePath = "bundle.pfx" };
        var load = Substitute.For<Func<string, string?, X509Certificate2Collection>>();
        X509Certificate2Collection initialBundle = [_local, _authority];
        load(tls.CertificatePath, null).Returns(initialBundle);
        _authorities = new(tls, new ManualTime(), NullLogger<Kernel>.Instance, load);
        _authorities.Refresh(_local);
        load(tls.CertificatePath, null).Throws(new CryptographicException());
    }

    void Because()
    {
        _authorities.Refresh(_unrelated);
        _bundle = _authorities.For();
    }

    [Fact] void should_return_only_the_previous_good_authorities() => _bundle.Cast<X509Certificate2>().ShouldContainOnly(_authority);
}
