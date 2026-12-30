// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;

namespace Cratis.Chronicle.ExternalServices.for_ExternalServiceSecrets.when_revealing;

public class both_forms : given.secrets_over_a_certificate
{
    ExternalServiceDefinition _fromEncrypted;
    ExternalServiceDefinition _fromPlain;
    ExternalServiceDefinition _operationsFromEncrypted;
    ExternalServiceDefinition _database;

    void Because()
    {
        var encrypted = _secrets.Protect(Http(Bearer));
        _fromEncrypted = _secrets.Reveal(encrypted);
        _operationsFromEncrypted = _secrets.RevealOperations(encrypted);
        _fromPlain = _secrets.Reveal(Http(Bearer));
        _database = _secrets.Reveal(_secrets.Protect(Database()));
    }

    [Fact] void should_read_an_encrypted_token() => TokenOf(_fromEncrypted).ShouldEqual(Token);
    [Fact] void should_read_a_plain_text_token() => TokenOf(_fromPlain).ShouldEqual(Token);
    [Fact] void should_read_an_encrypted_header() => HeaderOf(_fromEncrypted, "X-Api-Key").ShouldEqual(ApiKey);
    [Fact] void should_read_a_plain_text_header() => HeaderOf(_fromPlain, "X-Api-Key").ShouldEqual(ApiKey);
    [Fact] void should_read_an_encrypted_operation_header() => OperationHeaderOf(_operationsFromEncrypted, "X-Operation-Token").ShouldEqual(OperationApiKey);
    [Fact] void should_read_a_plain_text_operation_header() => OperationHeaderOf(_secrets.RevealOperations(Http(Bearer)), "X-Operation-Token").ShouldEqual(OperationApiKey);
    [Fact] void should_read_an_encrypted_database_password() => _database.Endpoint.Database!.Password.Value.ShouldEqual(DatabasePassword);
}
