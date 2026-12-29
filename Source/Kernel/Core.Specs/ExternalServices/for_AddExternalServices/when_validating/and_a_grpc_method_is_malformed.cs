// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.ExternalServices;
using FluentValidation.Results;

namespace Cratis.Chronicle.ExternalServices.for_AddExternalServices.when_validating;

public class and_a_grpc_method_is_malformed : Specification
{
    ValidationResult _result;

    void Because() => _result = new AddExternalServicesValidator().Validate(new AddExternalServices("store",
    [
        new ExternalServiceDefinition
        {
            Id = "c",
            Name = "Customers",
            Endpoint = new()
            {
                Type = ExternalServiceEndpointType.Grpc,
                Http = new() { Url = "https://customers" },
                Writes = new() { AllowWrites = true, Operations = new Dictionary<string, ExternalServiceOperation> { ["Put"] = new() { Role = ExternalServiceOperationRole.Upsert, Method = "NoSlash", KeyField = "id" } } }
            }
        }
    ]));

    [Fact] void should_be_invalid() => _result.IsValid.ShouldBeFalse();
    [Fact] void should_say_the_method_shape() => _result.ToString().ShouldContain("package.Service/Method");
}
