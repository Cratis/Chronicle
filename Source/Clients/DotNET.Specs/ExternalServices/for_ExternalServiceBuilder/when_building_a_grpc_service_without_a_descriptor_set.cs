// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.ExternalServices;

namespace Cratis.Chronicle.Specs.ExternalServices.for_ExternalServiceBuilder;

public class when_building_a_grpc_service_without_a_descriptor_set : Specification
{
    ExternalServiceDefinition _default;
    ExternalServiceDefinition _undone;

    void Because()
    {
        var plain = new Chronicle.ExternalServices.ExternalServiceBuilder();
        plain.Grpc("https://spectrum.example.com");
        _default = plain.Build("spectrum", "Spectrum");

        var undone = new Chronicle.ExternalServices.ExternalServiceBuilder();
        undone.Grpc("https://spectrum.example.com").WithGrpcDescriptorSet([1, 2, 3]).WithGrpcReflection();
        _undone = undone.Build("spectrum", "Spectrum");
    }

    [Fact] void should_send_no_schema_so_the_server_is_asked_by_reflection() => _default.Endpoint.Schema.ShouldBeNull();
    [Fact] void should_send_no_schema_after_going_back_to_reflection() => _undone.Endpoint.Schema.ShouldBeNull();
}
