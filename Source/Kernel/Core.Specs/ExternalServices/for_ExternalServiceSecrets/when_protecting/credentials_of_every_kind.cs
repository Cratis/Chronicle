// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;

namespace Cratis.Chronicle.ExternalServices.for_ExternalServiceSecrets.when_protecting;

public class credentials_of_every_kind : given.secrets_over_a_certificate
{
    ExternalServiceDefinition _basic;
    ExternalServiceDefinition _bearer;
    ExternalServiceDefinition _oauth;
    ExternalServiceDefinition _database;

    void Because()
    {
        _basic = _secrets.Protect(Http(Basic));
        _bearer = _secrets.Protect(Http(Bearer));
        _oauth = _secrets.Protect(Http(OAuth));
        _database = _secrets.Protect(Database());
    }

    [Fact] void should_encrypt_the_basic_password_with_a_key_id() => ExternalServiceSecrets.IsEncrypted(PasswordOf(_basic)).ShouldBeTrue();
    [Fact] void should_not_hold_the_basic_password() => PasswordOf(_basic).ShouldNotContain(Password);
    [Fact] void should_encrypt_the_bearer_token() => ExternalServiceSecrets.IsEncrypted(TokenOf(_bearer)).ShouldBeTrue();
    [Fact] void should_encrypt_the_oauth_client_secret() => ExternalServiceSecrets.IsEncrypted(ClientSecretOf(_oauth)).ShouldBeTrue();
    [Fact] void should_encrypt_the_database_password() => ExternalServiceSecrets.IsEncrypted(_database.Endpoint.Database!.Password.Value).ShouldBeTrue();
    [Fact] void should_encrypt_a_sensitive_service_header() => ExternalServiceSecrets.IsEncrypted(HeaderOf(_basic, "X-Api-Key")).ShouldBeTrue();
    [Fact] void should_encrypt_a_sensitive_operation_header() => ExternalServiceSecrets.IsEncrypted(OperationHeaderOf(_basic, "X-Operation-Token")).ShouldBeTrue();
    [Fact] void should_leave_a_header_that_is_not_sensitive() => HeaderOf(_basic, "Accept").ShouldEqual(Accept);
    [Fact] void should_leave_an_operation_header_that_is_not_sensitive() => OperationHeaderOf(_basic, "X-Tenant").ShouldEqual("acme");
    [Fact] void should_leave_what_is_not_a_credential() => _oauth.Endpoint.Http!.Authorization.AsT2.Authority.Value.ShouldEqual("https://authority");
    [Fact] void should_keep_the_username() => _basic.Endpoint.Http!.Authorization.AsT0.Username.Value.ShouldEqual("user");
}
