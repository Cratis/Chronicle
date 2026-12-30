// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Security.for_Encryption.when_encrypting;

public class and_the_value_fits_the_certificate : given.two_certificates
{
    string _result;

    void Because() => _result = EncryptionWith(_firstCertificate).Encrypt(new string('a', 190));

    [Fact] void should_keep_the_direct_format() => _result.StartsWith($"{Encryption.KeyIdPrefix}:{_firstCertificate.Thumbprint}:", StringComparison.Ordinal).ShouldBeTrue();
    [Fact] void should_read_back() => EncryptionWith(_firstCertificate).Decrypt(_result).ShouldEqual(new string('a', 190));
}
