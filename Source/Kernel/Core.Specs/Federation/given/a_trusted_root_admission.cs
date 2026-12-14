// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Federation.given;

/// <summary>
/// A kernel that trusts the root of an authority it does not run, with the root in a file, and the admission of peers by certificate.
/// </summary>
public class a_trusted_root_admission : a_peer_admission
{
    protected const string TrustDomain = "direct.example";

    protected System.Security.Cryptography.X509Certificates.X509Certificate2 _root;
    protected string _rootPath;
    protected FederationPeerAdmission _trusting;

    void Establish()
    {
        _root = AnotherAuthority();
        _rootPath = Path.Combine(Path.GetTempPath(), $"trusted-root-{Guid.NewGuid():N}.pem");
        File.WriteAllText(_rootPath, _root.ExportCertificatePem());
        var options = new ChronicleOptions
        {
            Federation = new()
            {
                Enabled = true,
                Hosted = new() { Enabled = false },
                Trust = new() { RootPath = _rootPath, Domain = TrustDomain }
            }
        };
        _trusting = new(_registry, _keys, Options.Create(options), _time);
    }

    void Destroy() => File.Delete(_rootPath);

    protected string Identity(string subject = "acme", string role = "kernel", string domain = TrustDomain) =>
        $"spiffe://{domain}/customer/{subject}/{role}/default";

    protected Task<FederationAdmission> AdmitTrusted(System.Security.Cryptography.X509Certificates.X509Certificate2? certificate) => _trusting.Admit(certificate);
}
