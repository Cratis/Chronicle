// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.ExternalServices;

namespace Cratis.Chronicle.Specs.ExternalServices.for_ExternalServiceBuilder;

public class when_building_a_grpc_service_with_a_descriptor_set_file : Specification
{
    readonly byte[] _descriptorSet = [9, 8, 7];
    string _path;
    ExternalServiceDefinition _result;

    void Establish()
    {
        _path = Path.GetTempFileName();
        File.WriteAllBytes(_path, _descriptorSet);
    }

    void Because()
    {
        var builder = new Chronicle.ExternalServices.ExternalServiceBuilder();
        builder.Grpc("https://spectrum.example.com").WithGrpcDescriptorSetFile(_path);
        _result = builder.Build("spectrum", "Spectrum");
    }

    void Destroy() => File.Delete(_path);

    [Fact] void should_carry_what_the_file_holds() => _result.Endpoint.Schema!.FileDescriptorSet.ShouldEqual(_descriptorSet);
}
