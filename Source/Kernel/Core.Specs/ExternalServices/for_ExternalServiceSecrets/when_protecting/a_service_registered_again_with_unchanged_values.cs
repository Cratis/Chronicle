// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;

namespace Cratis.Chronicle.ExternalServices.for_ExternalServiceSecrets.when_protecting;

public class a_service_registered_again_with_unchanged_values : given.secrets_over_a_certificate
{
    ExternalServiceDefinition _stored;
    ExternalServiceDefinition _again;
    ExternalServiceDefinition _changed;

    void Because()
    {
        _stored = _secrets.Protect(Http(Basic));
        _again = _secrets.Protect(Http(Basic), _stored);
        _changed = _secrets.Protect(Http(new Concepts.Security.BasicAuthorization("user", "another-password")), _stored);
    }

    [Fact] void should_keep_the_stored_text_of_the_password() => PasswordOf(_again).ShouldEqual(PasswordOf(_stored));
    [Fact] void should_keep_the_stored_text_of_a_header() => HeaderOf(_again, "X-Api-Key").ShouldEqual(HeaderOf(_stored, "X-Api-Key"));
    [Fact] void should_keep_the_stored_text_of_an_operation_header() => OperationHeaderOf(_again, "X-Operation-Token").ShouldEqual(OperationHeaderOf(_stored, "X-Operation-Token"));
    [Fact] void should_write_a_changed_password_again() => PasswordOf(_changed).ShouldNotEqual(PasswordOf(_stored));
    [Fact] void should_decrypt_the_changed_password() => PasswordOf(_secrets.Reveal(_changed)).ShouldEqual("another-password");
}
