// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.ExternalServices;

namespace Cratis.Chronicle.Specs.ExternalServices.for_ExternalServiceBuilder;

public class when_building_a_grpc_service_with_a_descriptor_set : Specification
{
    readonly byte[] _descriptorSet = [1, 2, 3];
    ExternalServiceDefinition _result;

    void Because()
    {
        var builder = new Chronicle.ExternalServices.ExternalServiceBuilder();
        builder.Grpc("https://spectrum.example.com").WithGrpcDescriptorSet(_descriptorSet);
        _result = builder.Build("spectrum", "Spectrum");
    }

    [Fact] void should_describe_the_service_with_the_descriptor() => _result.Endpoint.Schema!.Source.ShouldEqual(GrpcSchemaSource.Descriptor);
    [Fact] void should_carry_the_descriptor_set() => _result.Endpoint.Schema!.FileDescriptorSet.ShouldEqual(_descriptorSet);
    [Fact] void should_still_have_the_url() => _result.Endpoint.Http!.Url.ShouldEqual("https://spectrum.example.com");
}
