// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;

namespace Cratis.Chronicle.ExternalServices.for_ExternalServiceSecrets.when_checking;

public class for_plain_text_secrets : given.secrets_over_a_certificate
{
    bool _plain;
    bool _encrypted;
    bool _database;
    bool _none;
    bool _onlyAnOperationHeader;

    void Because()
    {
        _plain = _secrets.HasPlainTextSecrets(Http(Basic));
        _encrypted = _secrets.HasPlainTextSecrets(_secrets.Protect(Http(Basic)));
        _database = _secrets.HasPlainTextSecrets(Database());
        _none = _secrets.HasPlainTextSecrets(new("s", "S", new(ExternalServiceEndpointType.Http, new HttpEndpointConfiguration("https://s", ExternalServiceAuthorization.None, new Dictionary<string, string>()))));
        var protectedBasic = _secrets.Protect(Http(Basic));
        var operation = protectedBasic.Endpoint.Writes!.Operations["Put"];
        _onlyAnOperationHeader = _secrets.HasPlainTextSecrets(protectedBasic with
        {
            Endpoint = protectedBasic.Endpoint with
            {
                Writes = protectedBasic.Endpoint.Writes with
                {
                    Operations = new Dictionary<string, ExternalServiceOperation> { ["Put"] = operation with { Headers = new Dictionary<string, string> { ["X-Operation-Token"] = "plain" } } }
                }
            }
        });
    }

    [Fact] void should_find_a_plain_text_password() => _plain.ShouldBeTrue();
    [Fact] void should_find_nothing_in_an_encrypted_service() => _encrypted.ShouldBeFalse();
    [Fact] void should_find_a_plain_text_database_password() => _database.ShouldBeTrue();
    [Fact] void should_find_nothing_in_a_service_without_credentials() => _none.ShouldBeFalse();
    [Fact] void should_find_a_plain_text_operation_header() => _onlyAnOperationHeader.ShouldBeTrue();
}
