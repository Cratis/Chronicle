// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Security;

namespace Cratis.Chronicle.ExternalServices.for_ExternalServiceSecrets.when_protecting;

public class a_value_too_long_for_the_certificate : given.secrets_over_a_certificate
{
    Exception _exception;

    void Because() => _exception = Catch.Exception(() => _secrets.Protect(Http(new BearerTokenAuthorization(new string('t', 1000)))));

    [Fact] void should_refuse_with_a_message_naming_the_service() => _exception.ShouldBeOfExactType<ExternalServiceSecretNotEncryptable>();
    [Fact] void should_name_the_service() => _exception.Message.ShouldContain("'Service'");
    [Fact] void should_not_repeat_the_value() => _exception.Message.ShouldNotContain("tttt");
}
