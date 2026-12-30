// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.Concepts.Security;
using Mongo = Cratis.Chronicle.Storage.MongoDB.ExternalServices.ExternalServiceDefinitionConverters;
using Sql = Cratis.Chronicle.Storage.Sql.EventStores.ExternalServices.ExternalServiceDefinitionConverters;

namespace Cratis.Chronicle.ExternalServices.for_ExternalServiceStorageConverters;

public class when_round_tripping_encrypted_credentials : for_ExternalServiceSecrets.given.secrets_over_a_certificate
{
    ExternalServiceDefinition _encrypted;
    ExternalServiceDefinition _database;
    ExternalServiceDefinition _sql;
    ExternalServiceDefinition _mongo;
    ExternalServiceDefinition _sqlDatabase;
    ExternalServiceDefinition _mongoDatabase;

    void Because()
    {
        _encrypted = _secrets.Protect(Http(new BearerTokenAuthorization(Token)));
        _database = _secrets.Protect(Database());
        _sql = Sql.ToKernel(Sql.ToSql(_encrypted));
        _mongo = Mongo.ToKernel(Mongo.ToMongoDB(_encrypted));
        _sqlDatabase = Sql.ToKernel(Sql.ToSql(_database));
        _mongoDatabase = Mongo.ToKernel(Mongo.ToMongoDB(_database));
    }

    [Fact] void should_keep_the_encrypted_token_in_sql() => TokenOf(_sql).ShouldEqual(TokenOf(_encrypted));
    [Fact] void should_keep_the_encrypted_token_in_mongodb() => TokenOf(_mongo).ShouldEqual(TokenOf(_encrypted));
    [Fact] void should_keep_the_encrypted_header_in_sql() => HeaderOf(_sql, "X-Api-Key").ShouldEqual(HeaderOf(_encrypted, "X-Api-Key"));
    [Fact] void should_keep_the_encrypted_operation_header_in_mongodb() => OperationHeaderOf(_mongo, "X-Operation-Token").ShouldEqual(OperationHeaderOf(_encrypted, "X-Operation-Token"));
    [Fact] void should_keep_the_encrypted_database_password_in_sql() => _sqlDatabase.Endpoint.Database!.Password.Value.ShouldEqual(_database.Endpoint.Database!.Password.Value);
    [Fact] void should_keep_the_encrypted_database_password_in_mongodb() => _mongoDatabase.Endpoint.Database!.Password.Value.ShouldEqual(_database.Endpoint.Database!.Password.Value);
    [Fact] void should_still_decrypt_what_was_stored_in_sql() => TokenOf(_secrets.Reveal(_sql)).ShouldEqual(Token);
    [Fact] void should_still_decrypt_what_was_stored_in_mongodb() => TokenOf(_secrets.Reveal(_mongo)).ShouldEqual(Token);
}
