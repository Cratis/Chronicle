// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Security.for_Encryption.when_decrypting;

public class and_the_envelope_was_protected_by_the_previous_certificate : given.two_certificates
{
    string _longValue;
    string _beforeTheRotation;
    string _afterTheRotation;
    string _resultBefore;
    string _resultAfter;
    Exception _tampered;

    void Establish()
    {
        _longValue = new string('t', 2000);
        _beforeTheRotation = EncryptionWith(_firstCertificate).Encrypt(_longValue);
        _afterTheRotation = EncryptionWith(_secondCertificate, _firstCertificate).Encrypt(_longValue);
    }

    void Because()
    {
        var rotated = EncryptionWith(_secondCertificate, _firstCertificate);
        _resultBefore = rotated.Decrypt(_beforeTheRotation);
        _resultAfter = rotated.Decrypt(_afterTheRotation);
        var parts = _afterTheRotation.Split(':', 3);
        var bytes = Convert.FromBase64String(parts[2]);
        bytes[^1] ^= 1;
        _tampered = Catch.Exception(() => rotated.Decrypt($"{parts[0]}:{parts[1]}:{Convert.ToBase64String(bytes)}"));
    }

    [Fact] void should_read_what_the_previous_certificate_protected() => _resultBefore.ShouldEqual(_longValue);
    [Fact] void should_read_what_the_active_certificate_protects() => _resultAfter.ShouldEqual(_longValue);
    [Fact] void should_carry_the_key_id_of_the_previous_certificate() => _beforeTheRotation.StartsWith($"{Encryption.EnvelopePrefix}:{_firstCertificate.Thumbprint}:", StringComparison.Ordinal).ShouldBeTrue();
    [Fact] void should_carry_the_key_id_of_the_active_certificate() => _afterTheRotation.StartsWith($"{Encryption.EnvelopePrefix}:{_secondCertificate.Thumbprint}:", StringComparison.Ordinal).ShouldBeTrue();
    [Fact] void should_refuse_a_tampered_value() => (_tampered is System.Security.Cryptography.CryptographicException).ShouldBeTrue();
    [Fact] void should_recognise_the_same_certificate() => Encryption.IsProtectedBySameCertificate(_afterTheRotation, EncryptionWith(_secondCertificate).Encrypt(_longValue)).ShouldBeTrue();
}
