// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ExternalServices.for_ExternalServiceContractConverters;

public class when_converting_a_schema_that_is_reflection : Specification
{
    Concepts.ExternalServices.ExternalServiceDefinition _result;

    void Because() => _result = new Contracts.ExternalServices.ExternalServiceDefinition
    {
        Id = "spectrum",
        Name = "Spectrum",
        Endpoint = new()
        {
            Type = Contracts.ExternalServices.ExternalServiceEndpointType.Grpc,
            Http = new() { Url = "http://spectrum:50051" },
            Schema = new() { Source = Contracts.ExternalServices.GrpcSchemaSource.Reflection }
        }
    }.ToKernel();

    [Fact] void should_not_be_a_descriptor() => _result.Endpoint.Schema!.IsDescriptor.ShouldBeFalse();
    [Fact] void should_carry_no_descriptor_set() => _result.Endpoint.Schema!.FileDescriptorSet.ShouldBeNull();
}
