// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ExternalServices;

namespace Cratis.Chronicle.ExternalServices.for_ExternalServiceContractConverters;

public class when_round_tripping_a_grpc_service_with_a_descriptor : Specification
{
    readonly byte[] _descriptorSet = [10, 20, 30, 40];
    ExternalServiceDefinition _original;
    ExternalServiceDefinition _result;

    void Establish() => _original = new ExternalServiceDefinition(
        "spectrum",
        "Spectrum",
        new ExternalServiceEndpoint(
            ExternalServiceEndpointType.Grpc,
            new HttpEndpointConfiguration("http://spectrum:50051", ExternalServiceAuthorization.None, new Dictionary<string, string>()),
            Schema: new GrpcSchema(GrpcSchemaSource.Descriptor, _descriptorSet)));

    void Because() => _result = _original.ToContract().ToKernel();

    [Fact] void should_preserve_that_the_client_described_the_service() => _result.Endpoint.Schema!.IsDescriptor.ShouldBeTrue();
    [Fact] void should_preserve_the_descriptor_set() => _result.Endpoint.Schema!.FileDescriptorSet.ShouldEqual(_descriptorSet);
}
