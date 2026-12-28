// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.ExternalServices;
using FluentValidation.Results;

namespace Cratis.Chronicle.ExternalServices.for_AddExternalServices.when_validating;

public class and_a_grpc_service_uses_reflection : Specification
{
    ValidationResult _withoutSchema;
    ValidationResult _withReflection;

    void Because()
    {
        var validator = new AddExternalServicesValidator();
        _withoutSchema = validator.Validate(Request(null));
        _withReflection = validator.Validate(Request(new GrpcSchema { Source = GrpcSchemaSource.Reflection }));
    }

    static AddExternalServices Request(GrpcSchema? schema) => new("store",
    [
        new ExternalServiceDefinition
        {
            Id = "spectrum",
            Name = "Spectrum",
            Endpoint = new() { Type = ExternalServiceEndpointType.Grpc, Http = new() { Url = "http://spectrum:50051" }, Schema = schema }
        }
    ]);

    [Fact] void should_accept_it_without_a_schema() => _withoutSchema.IsValid.ShouldBeTrue();
    [Fact] void should_accept_it_with_a_reflection_schema() => _withReflection.IsValid.ShouldBeTrue();
}
