// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Concepts.Security;

namespace Cratis.Chronicle.ExternalServices.for_ExternalService;

public class when_reading_a_service_with_encrypted_credentials : for_ExternalServiceSecrets.given.secrets_over_a_certificate
{
    string _read;
    string _storedForm;

    void Because()
    {
        var stored = _secrets.Protect(Http(new OAuthAuthorization("https://authority", "client", ClientSecret)));
        _storedForm = stored.Endpoint.Http!.Authorization.AsT2.ClientSecret.Value;
        _read = JsonSerializer.Serialize(new[] { stored }.ToReadModel());
    }

    [Fact] void should_have_stored_the_secret_encrypted() => _storedForm.ShouldNotContain(ClientSecret);
    [Fact] void should_not_return_the_client_secret() => _read.ShouldNotContain(ClientSecret);
    [Fact] void should_not_return_the_encrypted_client_secret() => _read.ShouldNotContain(_storedForm);
    [Fact] void should_not_return_a_header_value() => _read.ShouldNotContain(ApiKey);
    [Fact] void should_not_return_an_encrypted_header_value() => _read.ShouldNotContain("crk1");
    [Fact] void should_not_return_an_operation_header_value() => _read.ShouldNotContain(OperationApiKey);
    [Fact] void should_still_say_that_the_header_has_a_value() => JsonElement.Parse(_read)[0].GetProperty("HeaderValuesSet").GetProperty("X-Api-Key").GetBoolean().ShouldBeTrue();
}
