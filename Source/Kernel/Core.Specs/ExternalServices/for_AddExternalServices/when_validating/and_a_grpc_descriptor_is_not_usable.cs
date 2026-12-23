// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.ExternalServices;
using FluentValidation.Results;

namespace Cratis.Chronicle.ExternalServices.for_AddExternalServices.when_validating;

public class and_a_grpc_descriptor_is_not_usable : Specification
{
    ValidationResult _result;

    void Because() => _result = new AddExternalServicesValidator().Validate(new AddExternalServices("store",
    [
        new ExternalServiceDefinition
        {
            Id = "spectrum",
            Name = "Spectrum",
            Endpoint = new()
            {
                Type = ExternalServiceEndpointType.Grpc,
                Http = new() { Url = "http://spectrum:50051" },
                Schema = new() { Source = GrpcSchemaSource.Descriptor, FileDescriptorSet = [0xFF, 0xFF, 0xFF, 0xFF, 0x01] }
            }
        }
    ]));

    [Fact] void should_be_invalid() => _result.IsValid.ShouldBeFalse();
    [Fact] void should_say_the_descriptor_set_is_not_usable() => _result.ToString().ShouldContain("descriptor set is not usable");
}
