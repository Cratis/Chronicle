// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.Concepts.Security;

namespace Cratis.Chronicle.ExternalServices.for_ExternalServiceSecrets.when_protecting;

public class a_value_too_long_for_the_certificate : given.secrets_over_a_certificate
{
    string _token;
    ExternalServiceDefinition _result;

    void Establish() => _token = "eyJhbGciOiJSUzI1NiJ9." + new string('t', 1000) + ".signature";

    void Because() => _result = _secrets.Protect(Http(new BearerTokenAuthorization(_token)));

    [Fact] void should_store_it_as_an_envelope() => _result.Endpoint.Http!.Authorization.AsT1.Token.Value.StartsWith("crk2:", StringComparison.Ordinal).ShouldBeTrue();
    [Fact] void should_not_store_the_value() => _result.Endpoint.Http!.Authorization.AsT1.Token.Value.ShouldNotContain("tttt");
    [Fact] void should_recognise_it_as_encrypted() => ExternalServiceSecrets.IsEncrypted(_result.Endpoint.Http!.Authorization.AsT1.Token.Value).ShouldBeTrue();
    [Fact] void should_reveal_the_value() => _secrets.Reveal(_result).Endpoint.Http!.Authorization.AsT1.Token.Value.ShouldEqual(_token);
    [Fact] void should_keep_the_stored_text_when_registered_again_unchanged() => _secrets.Protect(Http(new BearerTokenAuthorization(_token)), _result).Endpoint.Http!.Authorization.AsT1.Token.Value.ShouldEqual(_result.Endpoint.Http!.Authorization.AsT1.Token.Value);
}
