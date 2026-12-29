// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.ExternalServices;
using FluentValidation.Results;

namespace Cratis.Chronicle.ExternalServices.for_AddExternalServices.when_validating;

public class and_an_http_service_has_usable_write_operations : Specification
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
                Writes = new()
                {
                    AllowWrites = true,
                    Operations = new Dictionary<string, ExternalServiceOperation>
                    {
                        ["Put"] = new() { Role = ExternalServiceOperationRole.Upsert, Method = "PUT", Route = "/customers/{key}" },
                        ["Delete"] = new() { Role = ExternalServiceOperationRole.Remove, Method = "DELETE", Route = "/customers/{key}", Body = ExternalServiceOperationBody.Empty }
                    }
                }
            }
        }
    ]));

    [Fact] void should_be_valid() => _result.IsValid.ShouldBeTrue();
}
