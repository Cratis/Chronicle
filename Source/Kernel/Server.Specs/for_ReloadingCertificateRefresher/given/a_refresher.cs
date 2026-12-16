// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
using System.Security.Cryptography.X509Certificates;
using Cratis.Chronicle.Configuration;
namespace Cratis.Chronicle.Server.for_ReloadingCertificateRefresher.given;

public class a_refresher : Specification
{
    protected string _path;
    protected X509Certificate2 _certificate;
    protected int _failedCalls;
    internal ReloadingCertificate _reloading;
    internal given.RecordingLogger _logger = new();

    void Establish()
    {
        _path = Path.Combine(Path.GetTempPath(), $"chronicle-refresher-{Guid.NewGuid():N}.pfx");
        _certificate = CreateCertificate();
        File.WriteAllBytes(_path, _certificate.Export(X509ContentType.Pkcs12, "pw"));
        _reloading = new ReloadingCertificate(
            new Tls { Enabled = true, CertificatePath = _path, CertificatePassword = "pw" },
            _certificate,
            _ => { },
            _ =>
            {
                _failedCalls++;
                throw new InvalidOperationException("callback blew up");
            });
    }

    protected virtual X509Certificate2 CreateCertificate() =>
        for_ReloadingCertificate.given.TestCertificates.Create("CN=soon", DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(5));

    void Destroy()
    {
        _certificate.Dispose();
        if (File.Exists(_path))
        {
            File.Delete(_path);
        }
    }
}
