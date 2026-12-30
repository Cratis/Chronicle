// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.InMemory.Secrets;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Secrets.given;

public class a_database_secret_store : Specification
{
    protected const string Value = "super-secret-value";

    protected SecretStorage _storage;
    protected DatabaseSecretStore _store;
    protected X509Certificate2 _certificate;
    protected Encryption _encryption;
    protected X509Certificate2 _previousCertificate;
    readonly List<X509Certificate2> _certificates = [];

    void Establish()
    {
        _certificate = CreateCertificate("chronicle-specs-secrets");
        _previousCertificate = CreateCertificate("chronicle-specs-secrets-previous");
        _encryption = new Encryption(EncryptionCertificateRing.For(_certificate), Substitute.For<ILogger<Encryption>>());
        _storage = new SecretStorage();
        var storage = Substitute.For<IStorage>();
        var system = Substitute.For<ISystemStorage>();
        system.Secrets.Returns(_storage);
        storage.System.Returns(system);
        _store = new DatabaseSecretStore(storage, _encryption, TimeProvider.System);
    }

    void Destroy() => _certificates.ForEach(_ => _.Dispose());

    protected static Encryption EncryptionWith(params X509Certificate2[] certificates) =>
        new(EncryptionCertificateRing.For(certificates), Substitute.For<ILogger<Encryption>>());

    protected X509Certificate2 CreateCertificate(string name)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest($"CN={name}", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        _certificates.Add(certificate);
        return certificate;
    }
}
