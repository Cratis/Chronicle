// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.Concepts.Security;
using Cratis.Chronicle.Security;

namespace Cratis.Chronicle.ExternalServices.for_ExternalServiceSecrets.when_protecting;

public class and_no_certificate_is_configured : Specification
{
    Exception _withCredentials;
    Exception _withoutCredentials;

    void Because()
    {
        var encryption = Substitute.For<IEncryption>();
        encryption.Encrypt(Arg.Any<string>()).Returns(_ => throw new EncryptionCertificateNotConfigured());
        var secrets = new ExternalServiceSecrets(encryption);

        _withCredentials = Catch.Exception(() => secrets.Protect(ServiceWith(new BasicAuthorization("user", "password"))));
        _withoutCredentials = Catch.Exception(() => secrets.Protect(ServiceWith(ExternalServiceAuthorization.None)));
    }

    static ExternalServiceDefinition ServiceWith(ExternalServiceAuthorization authorization) => new("s", "S", new(ExternalServiceEndpointType.Http, new HttpEndpointConfiguration("https://s", authorization, new Dictionary<string, string>())));

    [Fact] void should_refuse_a_service_that_carries_credentials() => _withCredentials.ShouldBeOfExactType<EncryptionCertificateNotConfigured>();
    [Fact] void should_accept_a_service_that_carries_none() => _withoutCredentials.ShouldBeNull();
}
