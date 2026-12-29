// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.ExternalServices;
using FluentValidation.Results;

namespace Cratis.Chronicle.ExternalServices.for_AddExternalServices.when_validating;

public class and_a_database_service_has_writes : Specification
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
                Type = ExternalServiceEndpointType.PostgreSql,
                Database = new() { Host = "db", Database = "x" },
                Writes = new() { AllowWrites = true }
            }
        }
    ]));

    [Fact] void should_be_invalid() => _result.IsValid.ShouldBeFalse();
    [Fact] void should_say_only_http_or_grpc_can_be_written() => _result.ToString().ShouldContain("HTTP or gRPC");
}
