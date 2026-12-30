// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.Concepts.Security;

namespace Cratis.Chronicle.ExternalServices.for_ExternalServiceContractConverters;

public class when_round_tripping_a_grpc_service : Specification
{
    ExternalServiceDefinition _original;
    ExternalServiceDefinition _result;

    void Establish() => _original = new ExternalServiceDefinition(
        "Spectrum",
        "Spectrum",
        new ExternalServiceEndpoint(
            ExternalServiceEndpointType.Grpc,
            Http: new HttpEndpointConfiguration(
                "http://spectrum:50051",
                new BearerTokenAuthorization("the-token"),
                new Dictionary<string, string> { { "X-Tenant", "acme" } })));

    void Because() => _result = _original.ToContract().ToKernel();

    [Fact] void should_preserve_endpoint_type() => _result.Endpoint.Type.ShouldEqual(ExternalServiceEndpointType.Grpc);
    [Fact] void should_preserve_url() => _result.Endpoint.Http!.Url.Value.ShouldEqual("http://spectrum:50051");
    [Fact] void should_preserve_the_authorization() => _result.Endpoint.Http!.Authorization.Match(_ => false, _ => true, _ => false, _ => false, _ => false).ShouldBeTrue();
    [Fact] void should_preserve_headers() => _result.Endpoint.Http!.Headers["X-Tenant"].ShouldEqual("acme");
    [Fact] void should_have_no_database_configuration() => _result.Endpoint.Database.ShouldBeNull();
}
