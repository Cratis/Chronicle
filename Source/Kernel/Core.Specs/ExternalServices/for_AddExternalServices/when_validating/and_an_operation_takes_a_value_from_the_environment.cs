// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.ExternalServices;
using FluentValidation.Results;

namespace Cratis.Chronicle.ExternalServices.for_AddExternalServices.when_validating;

public class and_an_operation_takes_a_value_from_the_environment : Specification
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
                        ["Put"] = new()
                        {
                            Role = ExternalServiceOperationRole.Upsert,
                            Method = "PUT",
                            Route = "/customers/{key}",
                            BodyValues = new Dictionary<string, string> { ["password"] = "{env:CUSTOMER_PASSWORD}" }
                        }
                    }
                }
            }
        }
    ]));

    [Fact] void should_be_invalid() => _result.IsValid.ShouldBeFalse();
    [Fact] void should_say_environment_values_are_removed() => _result.ToString().ShouldContain("Environment values are removed");
    [Fact] void should_name_the_operation() => _result.ToString().ShouldContain("'Put'");
    [Fact] void should_name_the_property() => _result.ToString().ShouldContain("'password'");
}
