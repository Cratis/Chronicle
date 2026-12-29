// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.ExternalServices;
using FluentValidation.Results;

namespace Cratis.Chronicle.ExternalServices.for_AddExternalServices.when_validating;

public class and_an_http_route_is_absolute : Specification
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
                Type = ExternalServiceEndpointType.Http,
                Http = new() { Url = "https://customers" },
                Writes = new() { AllowWrites = true, Operations = new Dictionary<string, ExternalServiceOperation> { ["Put"] = new() { Role = ExternalServiceOperationRole.Upsert, Method = "PUT", Route = "https://elsewhere/{key}" } } }
            }
        }
    ]));

    [Fact] void should_be_invalid() => _result.IsValid.ShouldBeFalse();
    [Fact] void should_say_the_route_must_be_relative() => _result.ToString().ShouldContain("relative");
}
