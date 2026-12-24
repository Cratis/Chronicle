// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ExternalServices.for_ExternalServiceContractConverters;

public class when_converting_a_grpc_service_without_a_schema : Specification
{
    Concepts.ExternalServices.ExternalServiceDefinition _result;

    void Because() => _result = new Contracts.ExternalServices.ExternalServiceDefinition
    {
        Id = "spectrum",
        Name = "Spectrum",
        Endpoint = new()
        {
            Type = Contracts.ExternalServices.ExternalServiceEndpointType.Grpc,
            Http = new() { Url = "http://spectrum:50051" }
        }
    }.ToKernel();

    [Fact] void should_have_no_schema_so_the_server_is_asked() => _result.Endpoint.Schema.ShouldBeNull();
}
