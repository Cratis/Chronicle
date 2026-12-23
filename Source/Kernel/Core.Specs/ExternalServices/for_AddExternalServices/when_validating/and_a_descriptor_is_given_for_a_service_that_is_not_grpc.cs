// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.ExternalServices;
using FluentValidation.Results;

namespace Cratis.Chronicle.ExternalServices.for_AddExternalServices.when_validating;

public class and_a_descriptor_is_given_for_a_service_that_is_not_grpc : Specification
{
    ValidationResult _result;

    void Because() => _result = new AddExternalServicesValidator().Validate(new AddExternalServices("store",
    [
        new ExternalServiceDefinition
        {
            Id = "api",
            Name = "Api",
            Endpoint = new()
            {
                Type = ExternalServiceEndpointType.Http,
                Http = new() { Url = "https://api.example" },
                Schema = new() { Source = GrpcSchemaSource.Descriptor, FileDescriptorSet = [1] }
            }
        }
    ]));

    [Fact] void should_be_invalid() => _result.IsValid.ShouldBeFalse();
    [Fact] void should_say_it_is_only_for_grpc() => _result.ToString().ShouldContain("only for a gRPC external service");
}
