// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;

namespace Cratis.Chronicle.ExternalServices.for_ExternalServiceSecrets.when_protecting;

public class a_value_that_is_already_encrypted : given.secrets_over_a_certificate
{
    ExternalServiceDefinition _first;
    ExternalServiceDefinition _again;

    void Because()
    {
        _first = _secrets.Protect(Http(Basic));
        _again = _secrets.Protect(_first);
    }

    [Fact] void should_not_encrypt_it_again() => PasswordOf(_again).ShouldEqual(PasswordOf(_first));
    [Fact] void should_still_decrypt_to_the_password() => PasswordOf(_secrets.Reveal(_again)).ShouldEqual(Password);
}
