// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.Federation.for_FederationEnrolledIdentities;

public class when_installing_an_identity : given.a_shared_pending_key
{
    IEncryptionKeyStorage _custody;
    given.KeyEncryptionKeyFile _kekFiles;
    byte[] _kek;
    FederationEnrolledIdentities _identities;
    X509Certificate2 _authority;
    X509Certificate2 _certificate;
    FederationPendingKeyLease _lease;
    FederationEnrolledIdentity _loaded;
    FederationEnrolledIdentities _afterRestart;
    FederationEnrolledIdentity _loadedAfterRestart;
    FederationIdentityInstalled _event;
    string _eventAsJson;
    byte[] _pkcs8;

    async Task Establish()
    {
        _kekFiles = new();
        _custody = Substitute.For<IEncryptionKeyStorage>();
        var kekPath = _kekFiles.Create();
        _kek = Convert.FromBase64String(await File.ReadAllTextAsync(kekPath));
        _identities = new(_registry, given.KeyEncryptionKeyFile.Protection(kekPath, custody: _custody), _grainFactory);
        _afterRestart = new(_registry, given.KeyEncryptionKeyFile.Protection(kekPath, custody: _custody), _grainFactory);

        _authority = FederationCertificateAuthority.CreateAuthority("example", DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
        _lease = (await _identities.LeasePendingKey(Reason, StagedAt, StagedAt, null))!;
        _pkcs8 = _lease.Key.ExportPkcs8PrivateKey();
        var request = new CertificateRequest("CN=peer", _lease.Key, HashAlgorithmName.SHA256).CreateSigningRequest();
        _certificate = FederationCertificateAuthority.IssueClient(_authority, request, "spiffe://example/customer/acme/kernel/prod", DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddDays(14));
    }

    void Destroy()
    {
        _identities.Dispose();
        _afterRestart.Dispose();
        _authority.Dispose();
        _certificate.Dispose();
        _lease.Dispose();
        _kekFiles.Dispose();
    }

    async Task Because()
    {
        await _identities.Install(_lease, _certificate, _authority, "https://federation.example.com:35100/", FederationIssuanceReasons.Enrollment);
        _event = _registry.Appended.Select(_ => _.Event).OfType<FederationIdentityInstalled>().Single();
        _eventAsJson = JsonSerializer.Serialize(_event);
        _loaded = await _identities.Get();
        _loadedAfterRestart = await _afterRestart.Get();
    }

    [Fact] void should_record_the_identity() => _event.Identity.ShouldEqual("spiffe://example/customer/acme/kernel/prod");
    [Fact] void should_record_the_serial_number_and_expiry() => (_event.Serial, _event.NotAfter).ShouldEqual((_certificate.SerialNumber, new DateTimeOffset(_certificate.NotAfter)));
    [Fact] void should_not_keep_a_wrap_key_in_the_database() => _custody.ReceivedCalls().ShouldBeEmpty();
    [Fact] void should_not_record_the_private_key_in_the_clear() => _eventAsJson.ShouldNotContain(Convert.ToBase64String(_pkcs8));
    [Fact] void should_not_record_the_private_key_bytes() => Convert.FromBase64String(_event.ProtectedPrivateKey).AsSpan().IndexOf(_pkcs8.AsSpan(0, 32)).ShouldEqual(-1);
    [Fact] void should_not_record_the_key_encryption_key() => _eventAsJson.ShouldNotContain(Convert.ToBase64String(_kek));
    [Fact] void should_load_the_identity_with_a_working_key() => _loaded.Certificate.GetECDsaPrivateKey().SignData([1, 2, 3], HashAlgorithmName.SHA256).ShouldNotBeEmpty();
    [Fact] void should_load_the_same_key() => _loaded.Certificate.GetECDsaPrivateKey().ExportPkcs8PrivateKey().ShouldEqual(_pkcs8);
    [Fact] void should_load_the_identity_after_a_restart() => _loadedAfterRestart.Serial.ShouldEqual(_certificate.SerialNumber);
    [Fact] async Task should_delete_the_pending_key() => (await _storage.Get()).ShouldBeNull();
}
