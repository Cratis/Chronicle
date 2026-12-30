// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Security.for_Encryption.when_encrypting;

public class and_the_value_does_not_fit_the_certificate : given.two_certificates
{
    string _longValue;
    string _result;
    string _second;

    void Establish() => _longValue = "eyJhbGciOiJSUzI1NiJ9." + new string('x', 3000) + ".signature";

    void Because()
    {
        var encryption = EncryptionWith(_secondCertificate, _firstCertificate);
        _result = encryption.Encrypt(_longValue);
        _second = encryption.Encrypt(_longValue);
    }

    [Fact] void should_use_the_envelope_format() => _result.StartsWith($"{Encryption.EnvelopePrefix}:{_secondCertificate.Thumbprint}:", StringComparison.Ordinal).ShouldBeTrue();
    [Fact] void should_not_use_the_direct_format() => _result.StartsWith($"{Encryption.KeyIdPrefix}:", StringComparison.Ordinal).ShouldBeFalse();
    [Fact] void should_not_contain_the_value() => _result.Contains("xxxxxxxxxx", StringComparison.Ordinal).ShouldBeFalse();
    [Fact] void should_read_back() => EncryptionWith(_secondCertificate).Decrypt(_result).ShouldEqual(_longValue);
    [Fact] void should_use_a_fresh_data_key_for_every_value() => _second.ShouldNotEqual(_result);
    [Fact] void should_not_be_readable_without_the_certificate() => Catch.Exception(() => EncryptionWith(_firstCertificate).Decrypt(_result)).ShouldBeOfExactType<EncryptionCertificateNotInRing>();
}
