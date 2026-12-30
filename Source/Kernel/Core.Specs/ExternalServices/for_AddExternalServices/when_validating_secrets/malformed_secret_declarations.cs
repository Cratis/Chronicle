// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.ExternalServices;
using FluentValidation.Results;

namespace Cratis.Chronicle.ExternalServices.for_AddExternalServices.when_validating_secrets;

public class malformed_secret_declarations : Specification
{
    ValidationResult _badName;
    ValidationResult _bothFixedAndSecretHeader;
    ValidationResult _bothFixedAndSecretValue;
    ValidationResult _grpc;
    ValidationResult _noBody;
    ValidationResult _environmentValue;

    void Because()
    {
        _badName = Validate(_ => _.HeaderSecrets = new Dictionary<string, string> { ["X-Api-Key"] = "has a space" });
        _bothFixedAndSecretHeader = Validate(_ =>
        {
            _.Headers = new Dictionary<string, string> { ["X-Api-Key"] = "fixed" };
            _.HeaderSecrets = new Dictionary<string, string> { ["x-api-key"] = "orders-api-key" };
        });
        _bothFixedAndSecretValue = Validate(_ =>
        {
            _.BodyValues = new Dictionary<string, string> { ["client_secret"] = "fixed" };
            _.BodySecrets = new Dictionary<string, string> { ["client_secret"] = "orders-client-secret" };
        });
        _noBody = Validate(_ =>
        {
            _.Body = ExternalServiceOperationBody.Empty;
            _.BodySecrets = new Dictionary<string, string> { ["client_secret"] = "orders-client-secret" };
        });
        _environmentValue = Validate(_ => _.BodyValues = new Dictionary<string, string> { ["password"] = "{env:SECRET}" });
        _grpc = new AddExternalServicesValidator().Validate(new AddExternalServices("store",
        [
            new ExternalServiceDefinition
            {
                Id = "g",
                Name = "Grpc",
                Endpoint = new()
                {
                    Type = ExternalServiceEndpointType.Grpc,
                    Http = new() { Url = "https://grpc" },
                    Writes = new()
                    {
                        AllowWrites = true,
                        Operations = new Dictionary<string, ExternalServiceOperation>
                        {
                            ["Put"] = new() { Role = ExternalServiceOperationRole.Upsert, Method = "pkg.Service/Put", KeyField = "id", BodySecrets = new Dictionary<string, string> { ["x"] = "orders-client-secret" } }
                        }
                    }
                }
            }
        ]));
    }

    [Fact] void should_refuse_a_name_that_cannot_be_a_secret() => _badName.ToString().ShouldContain("not a valid secret name");
    [Fact] void should_refuse_a_header_with_both_a_fixed_value_and_a_secret() => _bothFixedAndSecretHeader.ToString().ShouldContain("both a fixed value and a stored secret");
    [Fact] void should_refuse_a_body_value_with_both_a_fixed_value_and_a_secret() => _bothFixedAndSecretValue.ToString().ShouldContain("both a fixed value and a stored secret");
    [Fact] void should_refuse_secrets_on_an_operation_without_a_body() => _noBody.ToString().ShouldContain("sends no body");
    [Fact] void should_refuse_secrets_on_a_grpc_operation() => _grpc.ToString().ShouldContain("only an HTTP operation can use");
    [Fact] void should_point_the_removed_environment_values_to_the_secrets() => _environmentValue.ToString().ShouldContain("body secrets");

    static ValidationResult Validate(Action<ExternalServiceOperation> configure)
    {
        var operation = new ExternalServiceOperation { Role = ExternalServiceOperationRole.Upsert, Method = "PUT", Route = "/customers/{key}" };
        configure(operation);
        return new AddExternalServicesValidator().Validate(new AddExternalServices("store",
        [
            new ExternalServiceDefinition
            {
                Id = "c",
                Name = "Customers",
                Endpoint = new()
                {
                    Type = ExternalServiceEndpointType.Http,
                    Http = new() { Url = "https://customers" },
                    Writes = new() { AllowWrites = true, Operations = new Dictionary<string, ExternalServiceOperation> { ["Put"] = operation } }
                }
            }
        ]));
    }
}
