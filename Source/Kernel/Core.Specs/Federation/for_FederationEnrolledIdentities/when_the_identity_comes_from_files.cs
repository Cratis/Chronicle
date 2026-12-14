// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Cratis.Chronicle.Configuration;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Federation.for_FederationEnrolledIdentities;

public class when_the_identity_comes_from_files : Specification
{
    const string Identity = "spiffe://direct.example/customer/acme/kernel/default";

    string _directory;
    X509Certificate2 _root;
    FederationEnrolledIdentities _identities;
    FederationEnrolledIdentity _loaded;
    Exception _install;

    void Establish()
    {
        _directory = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"dial-identity-{Guid.NewGuid():N}")).FullName;
        _root = FederationCertificateAuthority.CreateAuthority("direct.example", DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));

        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var csr = new CertificateRequest("CN=peer", key, HashAlgorithmName.SHA256).CreateSigningRequest();
        using var issued = FederationCertificateAuthority.IssueClient(_root, csr, Identity, DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddDays(14));
        using var withKey = issued.CopyWithPrivateKey(key);

        File.WriteAllText(Path.Combine(_directory, "identity.password"), "secret");
        File.WriteAllBytes(Path.Combine(_directory, "identity.pfx"), withKey.Export(X509ContentType.Pfx, "secret"));
        File.WriteAllText(Path.Combine(_directory, "root.pem"), _root.ExportCertificatePem());

        var options = new ChronicleOptions
        {
            Federation = new()
            {
                Dial = new()
                {
                    Enabled = true,
                    IdentityPath = Path.Combine(_directory, "identity.pfx"),
                    IdentityPasswordPath = Path.Combine(_directory, "identity.password"),
                    TrustRootPath = Path.Combine(_directory, "root.pem"),
                    Endpoint = "https://link.direct.example"
                }
            }
        };
        _identities = new(new given.FakeCertificateRegistry(), Substitute.For<IFederationKeyProtection>(), Options.Create(options));
    }

    void Destroy()
    {
        _identities.Dispose();
        _root.Dispose();
        Directory.Delete(_directory, true);
    }

    async Task Because()
    {
        _loaded = await _identities.Get();
        _install = await Catch.Exception(() => _identities.Install(ECDsa.Create(), _root, _root, "https://elsewhere", "test"));
    }

    [Fact] void should_have_an_identity() => _loaded.ShouldNotBeNull();
    [Fact] void should_carry_the_identity_of_the_certificate() => _loaded.Identity.ShouldEqual(Identity);
    [Fact] void should_trust_the_root_of_the_file() => _loaded.Authority.Thumbprint.ShouldEqual(_root.Thumbprint);
    [Fact] void should_dial_the_configured_endpoint() => _loaded.Endpoint.ShouldEqual("https://link.direct.example");
    [Fact] void should_hold_the_private_key() => _loaded.Certificate.HasPrivateKey.ShouldBeTrue();
    [Fact] void should_refuse_to_install_another_identity() => _install.ShouldBeOfExactType<InvalidOperationException>();
}
